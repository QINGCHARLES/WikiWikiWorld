using WikiWikiWorld.Web.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WikiWikiWorld.Web.Services;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Controllers.Api;
 
/// <summary>
/// API controller for managing articles.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="ArticleRevisionService">The article revision workflow service.</param>
/// <param name="FileUploadStorageService">The file upload storage service.</param>
/// <param name="MarkdownPipelineFactory">Parses saved text to check its infoboxes.</param>
/// <param name="InfoboxSchemas">The site infobox schemas the checks compare against.</param>
[Route("api/article")]
[ApiController]
[Produces("application/json")]
public class ArticleApiController(
    WikiWikiWorldDbContext Context,
    SiteResolverService SiteResolverService,
    ArticleRevisionService ArticleRevisionService,
    FileUploadStorageService FileUploadStorageService,
    IMarkdownPipelineFactory MarkdownPipelineFactory,
    InfoboxSchemaCatalog InfoboxSchemas) : ControllerBase
{
    /// <summary>
    /// Gets an article's current revision, or the revision named by a timestamp.
    /// </summary>
    /// <remarks>
    /// A requested revision that does not parse or does not exist is an error rather than a fallback to the current
    /// revision, so a client can never mistake the current text for an older one.
    /// </remarks>
    /// <param name="UrlSlug">The URL slug of the article.</param>
    /// <param name="Revision">The optional revision timestamp, <c>yyyyMMddHHmmss</c> with up to seven further fractional-second digits, in UTC; it matches the earliest revision created within the span those digits name.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>The requested or current revision; 400 for an unreadable timestamp; 404 when no such revision exists.</returns>
    [HttpGet("{UrlSlug}")]
    [ProducesResponseType<ArticleRevision>(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetArticleRevision(string UrlSlug, [FromQuery] string? Revision, CancellationToken CancellationToken)
    {
        if (string.IsNullOrWhiteSpace(UrlSlug))
        {
            return BadRequest("Invalid parameters.");
        }

        if (!string.IsNullOrWhiteSpace(Revision))
        {
            if (!RevisionDateParser.TryParseRevisionRange(Revision, out DateTimeOffset RevisionFrom, out DateTimeOffset RevisionUntil))
            {
                return BadRequest("Revision must be a UTC timestamp of 14 to 21 digits (yyyyMMddHHmmss plus optional fractional seconds).");
            }

            ArticleRevisionBySlugAndDateSpec SpecificSpec = new(UrlSlug, RevisionFrom, RevisionUntil);
            ArticleRevision? SpecificRevision = await Context.EditionArticles.WithSpecification(SpecificSpec).FirstOrDefaultAsync(CancellationToken);
            return SpecificRevision is null ? NotFound("Article revision not found.") : Ok(SpecificRevision);
        }

        ArticleRevisionsBySlugSpec CurrentSpec = new(UrlSlug, IsCurrent: true);
        ArticleRevision? CurrentRevision = await Context.EditionArticles.WithSpecification(CurrentSpec).FirstOrDefaultAsync(CancellationToken);

        if (CurrentRevision is null)
        {
            return NotFound("Article revision not found.");
        }

        return Ok(CurrentRevision);
    }

    /// <summary>
    /// Updates an article revision, optionally moving the article to <see cref="UpdateArticleRevisionModel.NewUrlSlug"/>.
    /// </summary>
    /// <param name="UrlSlug">The current URL slug of the article.</param>
    /// <param name="Model">The update model.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>409 for a stale base revision or occupied destination slug, otherwise the update result.</returns>
    [HttpPut("{UrlSlug}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ArticleSaveResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(string), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateArticleRevision(string UrlSlug, [FromBody] UpdateArticleRevisionModel Model, CancellationToken CancellationToken)
    {
        if (string.IsNullOrWhiteSpace(UrlSlug) || Model == null)
        {
            return BadRequest("Invalid parameters.");
        }

        // Model binding accepts an empty or whitespace-only string here; the update service would then throw (a 500).
        if (string.IsNullOrWhiteSpace(Model.Title) || string.IsNullOrWhiteSpace(Model.Text) || string.IsNullOrWhiteSpace(Model.RevisionReason))
        {
            return BadRequest("Title, Text, and RevisionReason are required and cannot be blank.");
        }

        if (ArticleSaveWarnings.FindRawCode(Model.Text, MarkdownPipelineFactory.GetPipeline()) is { Count: > 0 } Faults)
        {
            return BadRequest(ArticleSaveWarnings.DescribeRefusal(Faults));
        }

        (int SiteId, string Culture) = SiteResolverService.ResolveSiteAndCulture();

        string? UserId = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(UserId, out Guid ParsedUserId))
        {
            return Unauthorized("User ID not found in token.");
        }

        // An optional NewUrlSlug moves the article; the old address then redirects to it from the article page.
        string TargetUrlSlug = UrlSlug;
        if (!string.IsNullOrWhiteSpace(Model.NewUrlSlug))
        {
            TargetUrlSlug = ArticleUrlHelper.NormalizeLookupSlug(Model.NewUrlSlug.Trim());
            if (ArticleUrlHelper.IsRestrictedSlug(TargetUrlSlug))
            {
                return BadRequest("The new URL slug conflicts with a reserved system path.");
            }
            // Only a new address is checked, so an article that already has such a slug can still be updated.
            if (!TargetUrlSlug.Equals(ArticleUrlHelper.NormalizeLookupSlug(UrlSlug), StringComparison.OrdinalIgnoreCase)
                && ArticleUrlHelper.ContainsUrlBreakingCharacter(TargetUrlSlug))
            {
                return BadRequest("A URL slug cannot contain ?, # or %, because they break web addresses.");
            }
        }

        try
        {
            ArticleRevisionUpdateCommand Command = new(
                OriginalUrlSlug: UrlSlug,
                NewUrlSlug: TargetUrlSlug,
                SiteId: SiteId,
                Culture: Culture,
                Title: Model.Title,
                DisplayTitle: Model.DisplayTitle,
                Type: Model.Type,
                CanonicalFileId: Model.CanonicalFileId,
                Text: Model.Text,
                RevisionReason: Model.RevisionReason,
                CreatedByUserId: ParsedUserId,
                ExpectedRevisionId: Model.ExpectedRevisionId);

            await ArticleRevisionService.UpdateArticleAsync(Command, CancellationToken);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.NotFound)
        {
            return NotFound("Article not found. To create a new article, use the POST endpoint.");
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Conflict)
        {
            return Conflict(Ex.Message);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind is ArticleRevisionWorkflowFailureKind.Forbidden or ArticleRevisionWorkflowFailureKind.Locked)
        {
            return StatusCode(StatusCodes.Status403Forbidden, Ex.Message);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Invalid)
        {
            return BadRequest(Ex.Message);
        }

        return Ok(new ArticleSaveResult("Article revision updated successfully.", await FindSaveWarningsAsync(Model.Title, Model.Text, Model.DisplayTitle, Model.Type, TargetUrlSlug, SiteId, Culture, CancellationToken)));
    }

    /// <summary>
    /// Creates a new article revision. If creating a file article, accepts an optional uploaded file.
    /// </summary>
    /// <param name="UrlSlug">The URL slug of the article.</param>
    /// <param name="Title">The title of the article.</param>
    /// <param name="DisplayTitle">The optional display title.</param>
    /// <param name="Type">The type of the article.</param>
    /// <param name="Text">The article text.</param>
    /// <param name="RevisionReason">The revision reason.</param>
    /// <param name="Source">The optional source of the uploaded file.</param>
    /// <param name="File">An optional image or MP4 to attach to a File article.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>The result of the operation.</returns>
    [HttpPost("{UrlSlug}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ArticleSaveResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(string), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(string), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateArticleRevision(
        string UrlSlug,
        [FromForm] string Title,
        [FromForm] string? DisplayTitle,
        [FromForm] ArticleType Type,
        [FromForm] string Text,
        [FromForm] string RevisionReason,
        [FromForm] string? Source,
        [FromForm] IFormFile? File,
        CancellationToken CancellationToken)
    {
        if (string.IsNullOrWhiteSpace(UrlSlug) || string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Text) || string.IsNullOrWhiteSpace(RevisionReason))
        {
            return BadRequest("UrlSlug, Title, Text, and RevisionReason are required.");
        }

        if (ArticleSaveWarnings.FindRawCode(Text, MarkdownPipelineFactory.GetPipeline()) is { Count: > 0 } Faults)
        {
            return BadRequest(ArticleSaveWarnings.DescribeRefusal(Faults));
        }

        // A File article's slug is stored without its "file:" namespace (the page is /file:<slug>), as every lookup
        // expects. A slug sent with the prefix used to be stored with it, which made the file unreachable.
        if (Type == ArticleType.File)
        {
            UrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
        }

        if (ArticleUrlHelper.ContainsUrlBreakingCharacter(UrlSlug))
        {
            return BadRequest("A URL slug cannot contain ?, # or %, because they break web addresses.");
        }

        if (Type == ArticleType.File && (File is null || File.Length == 0))
        {
            return BadRequest("A file is required when creating a File-type article.");
        }
        
        if (Type != ArticleType.File && File is not null && File.Length > 0)
        {
            return BadRequest("Files can only be uploaded for File-type articles.");
        }

        string? UserId = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(UserId, out Guid ParsedUserId))
        {
            return Unauthorized("User ID not found in token.");
        }

        try
        {
            await ArticleRevisionService.EnsureMayCreateAsync(UrlSlug, Type, ParsedUserId, CancellationToken);
            await ArticleRevisionService.EnsureValidRedirectAsync(UrlSlug, Type, Text, CancellationToken);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Forbidden)
        {
            return StatusCode(StatusCodes.Status403Forbidden, Ex.Message);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Invalid)
        {
            return BadRequest(Ex.Message);
        }

        (int SiteId, string Culture) = SiteResolverService.ResolveSiteAndCulture();

        Guid CanonicalArticleId = Guid.NewGuid();
        Guid? CanonicalFileId = null;
        StagedFileUpload? StagedUpload = null;
        FileRevision? CreatedFile = null;

        if (Type == ArticleType.File && File is not null)
        {
            if (!FileUploadStorageService.CanStageUpload(File, out string ValidationError))
            {
                return BadRequest(ValidationError);
            }

            // Stage the upload under a recoverable temporary path. It is finalized only
            // after the database transaction commits (see below), so a crash never leaves
            // an orphaned final file with no committed revision.
            try
            {
                StagedUpload = await FileUploadStorageService.StageUploadedFileAsync(File, SiteId, Guid.NewGuid(), CancellationToken);
            }
            catch (VideoUploadException Failure)
            {
                return BadRequest(Failure.Message);
            }
            CanonicalFileId = StagedUpload.CanonicalFileId;
        }

        IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

        try
        {
            await Strategy.ExecuteAsync(async CT =>
            {
                await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

                ArticleRevisionsBySlugSpec Spec = new(UrlSlug, IsCurrent: true);
                ArticleRevision? ExistingArticle = await Context.EditionArticles
                    .AsNoTracking()
                    .WithSpecification(Spec)
                    .FirstOrDefaultAsync(CT);

                if (ExistingArticle is not null)
                {
                    throw new InvalidOperationException("An article with this URL slug already exists.");
                }

                if (Type == ArticleType.File && CanonicalFileId.HasValue && StagedUpload is not null)
                {
                    FileRevision NewFile = new()
                    {
                        CanonicalFileId = CanonicalFileId.Value,
                        StagingUploadId = StagedUpload.StagingUploadId,
                        Type = StagedUpload.Type,
                        Filename = StagedUpload.OriginalFileName,
                        MimeType = StagedUpload.ContentType,
                        FileSizeBytes = StagedUpload.FileSizeBytes,
                        ImageWidthPixels = StagedUpload.ImageWidthPixels > 0 ? StagedUpload.ImageWidthPixels : null,
                        ImageHeightPixels = StagedUpload.ImageHeightPixels > 0 ? StagedUpload.ImageHeightPixels : null,
                        Source = Source,
                        RevisionReason = "Initial upload",
                        SourceAndRevisionReasonCulture = Culture,
                        CreatedByUserId = ParsedUserId,
                        DateCreated = DateTimeOffset.UtcNow,
                        IsCurrent = true
                    };

                    Context.FileRevisions.Add(NewFile);
                    CreatedFile = NewFile;
                }

                ArticleRevision NewArticle = new()
                {
                    CanonicalArticleId = CanonicalArticleId,
                    SiteId = SiteId,
                    Culture = Culture,
                    Title = Title,
                    DisplayTitle = DisplayTitle,
                    UrlSlug = UrlSlug,
                    Type = Type,
                    CanonicalFileId = CanonicalFileId,
                    Text = Text,
                    RevisionReason = RevisionReason,
                    CreatedByUserId = ParsedUserId,
                    DateCreated = DateTimeOffset.UtcNow,
                    IsCurrent = true
                };

                Context.ArticleRevisions.Add(NewArticle);

                await Context.SaveChangesAsync(CT);

                await Transaction.CommitAsync(CT);
            }, CancellationToken);

            // Finalize the staged upload only after the transaction has committed. The
            // final path depends on the revision id assigned during SaveChanges, and
            // finalizing post-commit means a crash here leaves a recoverable staged file
            // (reclaimed by startup recovery) rather than an orphaned final file.
            if (StagedUpload is not null && CreatedFile is not null)
            {
                try
                {
                    FileUploadStorageService.FinalizeStagedUpload(StagedUpload, SiteId, CreatedFile.Id);
                }
                catch (Exception)
                {
                    // The article is committed and the staged file is recoverable, so this
                    // is a success: startup recovery finalizes the file. Reporting an error
                    // here would invite a duplicate-create retry.
                    return Ok(new ArticleSaveResult("Article created successfully. The uploaded file is awaiting filesystem recovery.", await FindSaveWarningsAsync(Title, Text, DisplayTitle, Type, UrlSlug, SiteId, Culture, CancellationToken)));
                }
            }
        }
        catch (InvalidOperationException Ex) when (Ex.Message.Contains("URL slug already exists"))
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            return Conflict(Ex.Message);
        }
        catch (Exception)
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            throw;
        }

        return Ok(new ArticleSaveResult("Article created successfully.", await FindSaveWarningsAsync(Title, Text, DisplayTitle, Type, UrlSlug, SiteId, Culture, CancellationToken)));
    }

    /// <summary>
    /// Gets the revision history for an article.
    /// </summary>
    /// <param name="UrlSlug">The URL slug of the article.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>A list of article revisions ordered by date descending.</returns>
    [HttpGet("{UrlSlug}/history")]
    [ProducesResponseType<List<ArticleRevisionHistoryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetArticleHistory(string UrlSlug, CancellationToken CancellationToken)
    {
        if (string.IsNullOrWhiteSpace(UrlSlug))
        {
            return BadRequest("URL slug is required.");
        }

        // First find the current revision to get the CanonicalArticleId
        ArticleRevisionsBySlugSpec CurrentSpec = new(UrlSlug, IsCurrent: true);
        ArticleRevision? CurrentRevision = await Context.EditionArticles
            .AsNoTracking()
            .WithSpecification(CurrentSpec)
            .FirstOrDefaultAsync(CancellationToken);

        if (CurrentRevision is null)
        {
            return NotFound("Article not found.");
        }

        // Get all revisions for this article
        List<ArticleRevisionHistoryDto> History = await Context.ArticleRevisions
            .Where(R => R.CanonicalArticleId == CurrentRevision.CanonicalArticleId)
            .OrderByDescending(R => R.DateCreated)
            .AsNoTracking()
            .Select(R => new ArticleRevisionHistoryDto(
                R.Id,
                R.Title,
                R.UrlSlug,
                R.IsCurrent,
                R.RevisionReason,
                R.CreatedByUserId,
                R.DateCreated))
            .ToListAsync(CancellationToken);

        return Ok(History);
    }

    /// <summary>
    /// Soft-deletes the current revision of an article. Requires the DeleteArticles permission (Senior Editor or
    /// Administrator), except for the caller's own user page.
    /// </summary>
    /// <param name="UrlSlug">The URL slug of the article.</param>
    /// <param name="Permissions">Decides whether the caller may delete pages other than its own user page.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>A success message or error; 403 when the caller lacks the permission.</returns>
    [HttpDelete("{UrlSlug}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(string), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(string), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteArticle(string UrlSlug, [FromServices] PermissionService Permissions, CancellationToken CancellationToken)
    {
        if (string.IsNullOrWhiteSpace(UrlSlug))
        {
            return BadRequest("URL slug is required.");
        }

        string? UserId = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(UserId, out Guid ParsedUserId))
        {
            return Unauthorized("User ID not found in token.");
        }

        try
        {
            bool MayDeleteArticles = await Permissions.HasPermissionAsync(User, Permission.DeleteArticles, CancellationToken);
            await ArticleRevisionService.DeleteArticleAsync(UrlSlug, ParsedUserId, MayDeleteArticles, CancellationToken);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.NotFound)
        {
            return NotFound("Article not found.");
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind is ArticleRevisionWorkflowFailureKind.Forbidden or ArticleRevisionWorkflowFailureKind.Locked)
        {
            return StatusCode(StatusCodes.Status403Forbidden, Ex.Message);
        }

        return Ok("Article deleted successfully.");
    }

    /// <summary>
    /// Lists what the author should fix in the saved title, display title and text (see
    /// <see cref="ArticleSaveWarnings.FindInIssueTitle"/>, <see cref="ArticleSaveWarnings.FindInDisplayTitle"/> and
    /// <see cref="ArticleSaveWarnings.Find"/>), so API authors such as agents learn about an issue title that breaks the
    /// house convention, Markdown emphasis in the display title, a misspelt infobox key, an email address, a raw
    /// YouTube address, a missing carousel cover, a category page that does not list its members, or an unusable issue navigation link.
    /// Runs after the save succeeds and never blocks it; <see cref="ArticleSaveWarnings.FindRawCode"/> holds the faults that do.
    /// </summary>
    /// <param name="Title">The title that was saved.</param>
    /// <param name="Text">The text that was saved.</param>
    /// <param name="DisplayTitle">The display title that was saved, if any.</param>
    /// <param name="Type">The saved article's type. Issue-article checks apply only to ordinary articles: a cover File
    /// article carries an issue Eyebrow, but its title ("Cover of …") and text follow other rules.</param>
    /// <param name="UrlSlug">The saved article's slug, which names the category a category page lists.</param>
    /// <param name="SiteId">The site the article belongs to.</param>
    /// <param name="Culture">The saved article's language, for counting a category's members.</param>
    /// <param name="CancellationToken">The cancellation token, for reading the issue's publication and counting members.</param>
    /// <returns>The warnings found, title and display-title warnings first; empty when there are none.</returns>
    private async Task<IReadOnlyList<string>> FindSaveWarningsAsync(string? Title, string? Text, string? DisplayTitle, ArticleType Type,
        string UrlSlug, int SiteId, string Culture, CancellationToken CancellationToken)
    {
        bool IsArticle = Type == ArticleType.Article;
        IssuePublication? Publication = IsArticle ? await ArticleRevisionService.FindIssuePublicationAsync(Title, Text, CancellationToken) : null;
        return
        [
            .. IsArticle ? ArticleSaveWarnings.FindInIssueTitle(Title, Text, Publication?.IssueNumbering) : [],
            .. ArticleSaveWarnings.FindInDisplayTitle(DisplayTitle),
            .. IsArticle ? ArticleSaveWarnings.FindInIssueDisplayTitle(DisplayTitle, Text, Publication) : [],
            .. ArticleSaveWarnings.Find(Text, MarkdownPipelineFactory.GetPipeline(), InfoboxSchemas, SiteId, IsArticle),
            .. IsArticle ? await ArticleSaveWarnings.FindGridProblemsAsync(Text, UrlSlug, Publication, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken) : [],
            .. await CoverCarouselExtension.FindUnresolvedReferencesAsync(Text, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken),
            .. await CategoryMembersExtension.FindPlacementProblemsAsync(Text, Type, UrlSlug, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken),
            .. await IssueNavigationExtension.FindProblemsAsync(Text, Type, UrlSlug, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken)
        ];
    }
}

/// <summary>
/// The body of a successful article save.
/// </summary>
/// <param name="Message">What was done.</param>
/// <param name="Warnings">Problems the author should fix that did not stop the save, such as infobox keys the
/// site's schema does not define, an issue title that breaks the house convention, Markdown emphasis in the display
/// title, email addresses or raw YouTube addresses
/// (see <see cref="ArticleSaveWarnings"/>).
/// Empty when there are none.</param>
public sealed record ArticleSaveResult(string Message, IReadOnlyList<string> Warnings);

/// <summary>
/// DTO for article revision history entries.
/// </summary>
/// <param name="Id">The revision ID.</param>
/// <param name="Title">The article title.</param>
/// <param name="UrlSlug">The URL slug.</param>
/// <param name="IsCurrent">Whether this is the current revision.</param>
/// <param name="RevisionReason">The reason for this revision.</param>
/// <param name="CreatedByUserId">The user who created this revision.</param>
/// <param name="DateCreated">When this revision was created.</param>
public sealed record ArticleRevisionHistoryDto(
    int Id,
    string Title,
    string UrlSlug,
    bool IsCurrent,
    string RevisionReason,
    Guid CreatedByUserId,
    DateTimeOffset DateCreated);

/// <summary>
/// Model for updating an article revision.
/// </summary>
public class UpdateArticleRevisionModel
{
    /// <summary>Reject the edit if the revision read by the caller is no longer current.</summary>
    public int? ExpectedRevisionId { get; set; }

    /// <summary>
    /// Gets or sets the canonical article identifier.
    /// </summary>
    public Guid? CanonicalArticleId { get; set; }

    /// <summary>
    /// Gets or sets the title of the article.
    /// </summary>
    public required string Title { get; set; }

    /// <summary>
    /// Gets or sets the display title of the article.
    /// </summary>
    public string? DisplayTitle { get; set; }

    /// <summary>
    /// Gets or sets the type of the article.
    /// </summary>
    public ArticleType Type { get; set; }

    /// <summary>
    /// Gets or sets the canonical file identifier.
    /// </summary>
    public Guid? CanonicalFileId { get; set; }

    /// <summary>
    /// Gets or sets the text content of the article.
    /// </summary>
    public required string Text { get; set; }

    /// <summary>
    /// Gets or sets the reason for the revision.
    /// </summary>
    public required string RevisionReason { get; set; }

    /// <summary>
    /// Gets or sets an optional new URL slug. When set and different from the route slug, the new revision is
    /// stored under this slug, keeping the article's identity and history; a <c>file:</c> prefix is ignored.
    /// Omit it or leave it empty to keep the current slug.
    /// </summary>
    public string? NewUrlSlug { get; set; }
}

