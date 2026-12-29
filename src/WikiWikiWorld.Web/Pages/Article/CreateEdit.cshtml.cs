using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.Services;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Page model for creating and editing articles.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="UserManager">The user manager.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="ArticleRevisionService">The article revision workflow service.</param>
/// <param name="FileUploadStorageService">The file upload storage service.</param>
/// <param name="MarkdownPipelineFactory">Parses saved text to check its infoboxes.</param>
/// <param name="InfoboxSchemas">The site infobox schemas the checks compare against.</param>
/// <param name="CacheVersions">Invalidates cached references when a file replacement commits.</param>
/// <param name="Permissions">Supplies the account's roles, which decide whether it may edit a locked article.</param>
[Authorize]
public sealed class CreateEditModel(
    WikiWikiWorldDbContext Context,
    UserManager<User> UserManager,
    SiteResolverService SiteResolverService,
    ArticleRevisionService ArticleRevisionService,
    FileUploadStorageService FileUploadStorageService,
    IMarkdownPipelineFactory MarkdownPipelineFactory,
    InfoboxSchemaCatalog InfoboxSchemas,
    EditionCacheVersions CacheVersions,
    PermissionService Permissions)
    : BasePageModel(SiteResolverService)
{
    /// <summary>Gets the server's video upload limit for the file picker.</summary>
    public int MaxVideoUploadSizeBytes => FileUploadStorageService.MaxVideoUploadSizeBytes;

    /// <summary>
    /// Gets or sets the requested or submitted slug, including a prefilled slug for a new user page.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string? UrlSlug { get; set; }

    // Original slug for edit mode (persists the original value during postback)
    /// <summary>
    /// Gets or sets the original URL slug to track changes during editing.
    /// </summary>
    [BindProperty]
    public string OriginalUrlSlug { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the article title.
    /// </summary>
    [BindProperty]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the article display title.
    /// </summary>
    [BindProperty]
    public string DisplayTitle { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the article markdown content.
    /// </summary>
    [BindProperty]
    public string ArticleText { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the selected article type.
    /// </summary>
    [BindProperty]
    public ArticleType SelectedType { get; set; } = ArticleType.Article;

    /// <summary>
    /// The longest edit summary accepted, in characters; the form's <c>maxlength</c> and the server check share it.
    /// </summary>
    public const int MaxEditSummaryLength = 500;

    /// <summary>
    /// Gets or sets the editor's optional summary of this change, stored as the new revision's reason.
    /// </summary>
    /// <remarks>
    /// Never prefilled from the current revision, so one editor's reason cannot carry over to the next save. When left
    /// blank, each save path stores its own fixed reason instead (see <see cref="ResolveRevisionReason"/>).
    /// </remarks>
    [BindProperty]
    public string? EditSummary { get; set; }

    /// <summary>
    /// Gets or sets an optional file upload.
    /// </summary>
    [BindProperty]
    public IFormFile? UploadedFile { get; set; }

    /// <summary>
    /// Gets any error message generated during processing.
    /// </summary>
    public string ErrorMessage { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the article types the editor offers. A saved File page offers only the types that
    /// <see cref="WikiWikiWorld.Web.Services.ArticleRevisionService.MayChangeType"/> accepts for it.
    /// </summary>
    public IReadOnlyList<ArticleType> AvailableArticleTypes => [.. Enum.GetValues<ArticleType>()
        .Where(Type => Type != ArticleType.User
            && (SavedArticle is null || WikiWikiWorld.Web.Services.ArticleRevisionService.MayChangeType(SavedArticle.Type, Type)))];

	/// <summary>Gets whether an existing revision was loaded or submitted for editing; a prefilled creation slug alone is not an edit.</summary>
	public bool IsEditMode => !string.IsNullOrWhiteSpace(OriginalUrlSlug);

	/// <summary>Provides the saved identity for the heading and navigation independently of unsaved title, slug and type changes.</summary>
	public ArticleRevision? SavedArticle { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the current article can be reverted to a previous revision.
    /// </summary>
    public bool CanRevert { get; private set; }

    /// <summary>
    /// Gets the existing file revision for this article if it has an associated file.
    /// </summary>
    public FileRevision? ExistingFileRevision { get; private set; }

    /// <summary>
    /// Gets the public image URL for the existing file revision, if available.
    /// </summary>
    public string? ExistingFileImageUrl { get; private set; }

    /// <summary>
    /// Gets a value indicating whether this article has an existing file associated with it.
    /// </summary>
    public bool HasExistingFile => ExistingFileRevision is not null;

	/// <summary>
	/// Loads an existing article for editing, offers creation of the authenticated owner's missing user page, or starts a
	/// missing category page (a <c>category:</c> slug) as a Category article titled with the category's label and listing
	/// its members with <c>{{CategoryMembers}}</c>.
	/// </summary>
	/// <param name="CancellationToken">Cancels article lookup and edit-state loading.</param>
	/// <returns>The editor, a canonical redirect, a redirect to a locked article the account may not edit, or an authentication/ownership/missing-article response.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken = default)
	{
		if (User.Identity?.IsAuthenticated != true) return Challenge();
		OriginalUrlSlug = string.Empty;
		if (string.IsNullOrWhiteSpace(UrlSlug)) return Page();

		string RequestedUrlSlug = UrlSlug;
		UrlSlug = ArticleUrlHelper.NormalizeLookupSlug(UrlSlug);
		ArticleRevisionsBySlugSpec Spec = new(UrlSlug, IsCurrent: true);
		ArticleRevision? CurrentArticle = await Context.EditionArticles.AsNoTracking().WithSpecification(Spec).FirstOrDefaultAsync(CancellationToken);
		if (CurrentArticle is null)
		{
			// "Write this page" on a category's automatic page: start a Category page that already lists the members.
			if (UrlSlug.StartsWith(CategoryMembersExtension.SlugPrefix, StringComparison.OrdinalIgnoreCase)
				&& CategoryMembersExtension.CategorySlugOf(UrlSlug) is { Length: > 0 } CategorySlug)
			{
				ModelState.Remove(nameof(UrlSlug));
				Title = await CategoryMembersExtension.FindLabelAsync(Context, MarkdownPipelineFactory.GetPipeline(), CategorySlug,
					SiteId, Culture, CancellationToken);
				SelectedType = ArticleType.Category;
				ArticleText = CategoryMembersExtension.Marker + "\n";
				return Page();
			}
			if (!UrlSlug.StartsWith('@')) return NotFound("Article not found.");
			User? CurrentUser = await UserManager.GetUserAsync(User);
			if (CurrentUser?.UserName is not string UserName) return Challenge();
			if (!string.Equals(UrlSlug[1..], UserName, StringComparison.OrdinalIgnoreCase)) return Forbid();

			UrlSlug = $"@{UserName}";
			ModelState.Remove(nameof(UrlSlug));
			Title = UrlSlug;
			DisplayTitle = $"User: {UserName}";
			SelectedType = ArticleType.User;
			return Page();
		}

		if (ArticleUrlHelper.RequiresCanonicalRedirect(RequestedUrlSlug, CurrentArticle.Type))
			return RedirectPermanent($"{ArticleUrlHelper.BuildArticlePath(CurrentArticle)}/edit");

		// The article page explains the lock and links to Talk.
		ArticleLock? Lock = await ArticleLockRules.FindAsync(Context, CurrentArticle.CanonicalArticleId, CancellationToken);
		if (!await ArticleLockRules.MayEditAsync(Permissions, User, Lock, CancellationToken))
			return Redirect(ArticleUrlHelper.BuildArticlePath(CurrentArticle));

		OriginalUrlSlug = CurrentArticle.UrlSlug;
		// Model binding may have retained a file: prefix; the form edits the database's bare slug.
		ModelState.Remove(nameof(UrlSlug));
		UrlSlug = CurrentArticle.UrlSlug;
		Title = CurrentArticle.Title;
		DisplayTitle = CurrentArticle.DisplayTitle ?? string.Empty;
		ArticleText = CurrentArticle.Text;
		SelectedType = CurrentArticle.Type;
		await PopulateEditStateAsync(CurrentArticle, CancellationToken);
		return Page();
	}

    /// <summary>
    /// Handles the POST request to revert an article to a previous revision.
    /// </summary>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>A redirect or page result.</returns>
    public async Task<IActionResult> OnPostRevertAsync(CancellationToken CancellationToken)
    {
        // Ensure user is authenticated
        if (!User.Identity?.IsAuthenticated ?? true)
        {
            return Challenge();
        }

        Guid? CurrentUserId = GetCurrentUserId();
        if (CurrentUserId is null)
        {
            return Challenge();
        }

        if (string.IsNullOrWhiteSpace(OriginalUrlSlug))
        {
             return NotFound("Article not found.");
        }

        try
        {
            ArticleRevision PreviousRevision = await ArticleRevisionService.RevertToPreviousRevisionAsync(OriginalUrlSlug, CurrentUserId.Value, CancellationToken);
            return Redirect(ArticleUrlHelper.BuildArticlePath(PreviousRevision));
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Forbidden)
        {
             return Forbid();
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Locked)
        {
             // The editor redirects to the article, whose notice names the roles that may edit.
             UrlSlug = OriginalUrlSlug;
             return await OnGetAsync(CancellationToken);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.NotFound && Ex.Message == "Article not found.")
        {
             return NotFound("Article not found.");
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.NotFound)
        {
             ErrorMessage = Ex.Message;
             return await OnGetAsync(CancellationToken);
        }
    }

	/// <summary>Tracks whether the image revision already committed before a later step reported an error.</summary>
	private bool UploadRevisionCommitted { get; set; }

	/// <summary>Saves the draft, restoring the published article context on a failed form post. Enhanced uploads receive JSON instead.</summary>
	/// <param name="CancellationToken">Cancels the revision or file workflow.</param>
	/// <returns>The ordinary form result, or the saved URL or error for an enhanced upload.</returns>
	public async Task<IActionResult> OnPostAsync(CancellationToken CancellationToken)
	{
		IActionResult Result = await SaveArticleAsync(CancellationToken);
		if (UploadedFile is not { Length: > 0 } || Request.Headers.Accept != "application/json")
		{
			if (Result is PageResult && IsEditMode)
			{
				ArticleRevisionsBySlugSpec Spec = new(OriginalUrlSlug, IsCurrent: true);
				ArticleRevision? Saved = await Context.EditionArticles.AsNoTracking().WithSpecification(Spec).FirstOrDefaultAsync(CancellationToken);
				if (Saved is not null)
				{
					await PopulateEditStateAsync(Saved, CancellationToken);
				}
			}
			return Result;
		}

		return Result switch
		{
			RedirectResult Saved => new JsonResult(new { Url = Saved.Url }),
			PageResult when ErrorMessage is not null => new JsonResult(new { Error = ErrorMessage })
			{
				StatusCode = UploadRevisionCommitted ? StatusCodes.Status409Conflict : StatusCodes.Status422UnprocessableEntity
			},
			_ => Result
		};
	}

	/// <summary>Creates or edits the submitted article, retaining draft values and mode on validation failure.</summary>
	/// <param name="CancellationToken">Cancels the revision or file workflow.</param>
	/// <returns>A redirect after saving, the submitted form with errors, or an authentication/ownership refusal.</returns>
	/// <remarks>
	/// The editor processes uploads for File articles and retains its validation for User and Redirect articles.
	/// </remarks>
	private async Task<IActionResult> SaveArticleAsync(CancellationToken CancellationToken)
	{
		if (User.Identity?.IsAuthenticated != true) return Challenge();
		Guid? CurrentUserId = GetCurrentUserId();
		if (CurrentUserId is null) return Challenge();

		if (UrlSlug?.StartsWith('@') == true)
		{
			if (!string.Equals(User.Identity?.Name, UrlSlug[1..], StringComparison.OrdinalIgnoreCase)) return Forbid();
			SelectedType = ArticleType.User;
			if (UploadedFile is { Length: > 0 })
			{
				ErrorMessage = SharedResource.Text("User home pages cannot have an attached file.");
				return Page();
			}
		}

		// A file picked before a type change can still be submitted by the native form.
		if (SelectedType is not (ArticleType.File or ArticleType.Redirect)) UploadedFile = null;

		if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(UrlSlug) || string.IsNullOrWhiteSpace(ArticleText))
		{
			ErrorMessage = SharedResource.Text("All required fields must be filled out.");
			return Page();
		}
		if (ArticleUrlHelper.IsRestrictedSlug(UrlSlug))
		{
			ErrorMessage = SharedResource.Text("The chosen URL slug conflicts with a reserved system path and cannot be used.");
			return Page();
		}
		// Only a new address is checked, so an article that already has such a slug can still be edited.
		bool IsNewSlug = !IsEditMode || !string.Equals(UrlSlug, OriginalUrlSlug, StringComparison.OrdinalIgnoreCase);
		if (IsNewSlug && ArticleUrlHelper.ContainsUrlBreakingCharacter(UrlSlug))
		{
			ErrorMessage = SharedResource.Text("A URL slug cannot contain ?, # or %, because they break web addresses.");
			return Page();
		}
		EditSummary = EditSummary?.Trim();
		if (EditSummary?.Length > MaxEditSummaryLength)
		{
			ErrorMessage = SharedResource.Format("The edit summary can be at most {0} characters.", MaxEditSummaryLength);
			return Page();
		}

		if (ArticleSaveWarnings.FindRawCode(ArticleText, MarkdownPipelineFactory.GetPipeline()) is { Count: > 0 } Faults)
		{
			ErrorMessage = ArticleSaveWarnings.DescribeRefusal(Faults);
			return Page();
		}

		return IsEditMode
			? await HandleEditAsync(CurrentUserId.Value, CancellationToken)
			: await HandleCreateAsync(CurrentUserId.Value, CancellationToken);
	}

    /// <summary>
    /// Redirects to the article just saved. When <see cref="ArticleSaveWarnings.FindInIssueTitle"/>,
    /// <see cref="ArticleSaveWarnings.FindInDisplayTitle"/> or <see cref="ArticleSaveWarnings.Find"/> reports problems
    /// (an issue title off the house convention, Markdown emphasis in the display title, infobox errors, email
    /// addresses, raw YouTube addresses, missing carousel covers, a category page that does not list its members, or invalid issue navigation), they are left in
    /// <see cref="Microsoft.AspNetCore.Mvc.RazorPages.PageModel.TempData"/> so the article page shows them, once, to
    /// the editor who saved. These problems never block the save; <see cref="ArticleSaveWarnings.FindRawCode"/> finds those that do.
    /// </summary>
    /// <param name="CancellationToken">The cancellation token, for reading an issue's publication.</param>
    /// <returns>A redirect to the saved article.</returns>
    private async Task<RedirectResult> RedirectToSavedArticleAsync(CancellationToken CancellationToken)
    {
        // Issue-article checks apply only to ordinary articles; a cover File article carries an issue Eyebrow too.
        bool IsArticle = SelectedType == ArticleType.Article;
        IssuePublication? Publication = IsArticle ? await ArticleRevisionService.FindIssuePublicationAsync(Title, ArticleText, CancellationToken) : null;
        IReadOnlyList<string> Problems =
        [
            .. IsArticle ? ArticleSaveWarnings.FindInIssueTitle(Title, ArticleText, Publication?.IssueNumbering) : [],
            .. ArticleSaveWarnings.FindInDisplayTitle(DisplayTitle),
            .. IsArticle ? ArticleSaveWarnings.FindInIssueDisplayTitle(DisplayTitle, ArticleText, Publication) : [],
            .. ArticleSaveWarnings.Find(ArticleText, MarkdownPipelineFactory.GetPipeline(), InfoboxSchemas, SiteId, IsArticle),
            .. IsArticle ? await ArticleSaveWarnings.FindGridProblemsAsync(ArticleText, UrlSlug, Publication, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken) : [],
            .. await CoverCarouselExtension.FindUnresolvedReferencesAsync(ArticleText, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken),
            .. await CategoryMembersExtension.FindPlacementProblemsAsync(ArticleText, SelectedType, UrlSlug, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken),
            .. await IssueNavigationExtension.FindProblemsAsync(ArticleText, SelectedType, UrlSlug, Context,
                MarkdownPipelineFactory.GetPipeline(), SiteId, Culture, CancellationToken)
        ];
        if (Problems.Count > 0)
        {
            TempData[ArticleSaveWarnings.SaveWarningsTempDataKey] = Problems.ToArray();
            TempData[ArticleSaveWarnings.SaveWarningsSlugTempDataKey] = UrlSlug;
        }
        return Redirect(ArticleUrlHelper.BuildArticlePath(UrlSlug!, SelectedType));
    }

    /// <summary>
    /// Handles the creation of a new article.
    /// </summary>
    /// <param name="CurrentUserId">The ID of the current user.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>A redirect to the new article or a page with errors.</returns>
    private async Task<IActionResult> HandleCreateAsync(Guid CurrentUserId, CancellationToken CancellationToken)
    {
        // Creation writes its own revision, so it applies the shared user-page and redirect rules explicitly.
        if (SelectedType == ArticleType.Redirect && UploadedFile is { Length: > 0 })
        {
            ErrorMessage = SharedResource.Text("Redirect pages cannot have an attached file.");
            return Page();
        }

        try
        {
            await ArticleRevisionService.EnsureMayCreateAsync(UrlSlug!, SelectedType, CurrentUserId, CancellationToken);
            await ArticleRevisionService.EnsureValidRedirectAsync(UrlSlug!, SelectedType, ArticleText, CancellationToken);
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Forbidden)
        {
            return Forbid();
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Invalid)
        {
            ErrorMessage = Ex.Message;
            return Page();
        }

        // Check if article with this slug already exists
        ArticleRevisionsBySlugSpec Spec = new(UrlSlug!, IsCurrent: true);
        ArticleRevision? ExistingArticle = await Context.EditionArticles.AsNoTracking().WithSpecification(Spec).FirstOrDefaultAsync(CancellationToken);

        if (ExistingArticle is not null)
        {
            ErrorMessage = SharedResource.Text("An article with this URL slug already exists.");
            return Page();
        }
        Guid CanonicalArticleId = Guid.NewGuid();
        Guid? CanonicalFileId = null;
        StagedFileUpload? StagedUpload = null;
        FileRevision? CreatedFileRevision = null;

        if (UploadedFile is not null && UploadedFile.Length > 0)
        {
            if (!FileUploadStorageService.CanStageUpload(UploadedFile, out string ValidationError))
            {
                ErrorMessage = ValidationError;
                return Page();
            }

            try
            {
                StagedUpload = await FileUploadStorageService.StageUploadedFileAsync(UploadedFile, SiteId, Guid.NewGuid(), CancellationToken);
                CanonicalFileId = StagedUpload.CanonicalFileId;
            }
            catch (Exception Ex) when (Ex is not OperationCanceledException)
            {
                await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
                ErrorMessage = SharedResource.Format("Error uploading file: {0}", Ex.Message);
                return Page();
            }
        }

        try
        {
            IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

            await Strategy.ExecuteAsync(async CT =>
            {
                await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

                ArticleRevision? ExistingArticleInsideTransaction = await Context.EditionArticles
                    .AsNoTracking()
                    .WithSpecification(Spec)
                    .FirstOrDefaultAsync(CT);

                if (ExistingArticleInsideTransaction is not null)
                {
                    await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
                    throw new InvalidOperationException("An article with this URL slug already exists.");
                }

                if (CanonicalFileId.HasValue &&
                    StagedUpload is not null)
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
                        Source = null,
                        RevisionReason = "Initial upload",
                        SourceAndRevisionReasonCulture = Culture,
                        CreatedByUserId = CurrentUserId,
                        DateCreated = DateTimeOffset.UtcNow,
                        IsCurrent = true
                    };

                    Context.FileRevisions.Add(NewFile);

                    // Captured so the file can be finalized at its per-revision path
                    // after SaveChanges assigns the revision id.
                    CreatedFileRevision = NewFile;
                }

                ArticleRevision NewArticle = new()
                {
                    CanonicalArticleId = CanonicalArticleId,
                    SiteId = SiteId,
                    Culture = Culture,
                    Title = Title,
                    DisplayTitle = DisplayTitle,
                    UrlSlug = UrlSlug!,
                    Type = SelectedType,
                    CanonicalFileId = CanonicalFileId,
                    Text = ArticleText,
                    RevisionReason = ResolveRevisionReason("New article creation"),
                    CreatedByUserId = CurrentUserId,
                    DateCreated = DateTimeOffset.UtcNow,
                    IsCurrent = true
                };

                Context.ArticleRevisions.Add(NewArticle);

                await Context.SaveChangesAsync(CT);

                await Transaction.CommitAsync(CT);
            }, CancellationToken);

            if (StagedUpload is not null && CreatedFileRevision is not null)
            {
                UploadRevisionCommitted = true;
                try
                {
                    FileUploadStorageService.FinalizeStagedUpload(StagedUpload, SiteId, CreatedFileRevision.Id);
                }
                catch (Exception Ex)
                {
                    ErrorMessage = SharedResource.Format("Article was created, but the uploaded file is still waiting for filesystem recovery: {0}", Ex.Message);
                    return Page();
                }
            }

            return await RedirectToSavedArticleAsync(CancellationToken);
        }
        catch (InvalidOperationException Ex) when (Ex.Message.Contains("URL slug already exists"))
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            ErrorMessage = Ex.Message;
            return Page();
        }
        catch (Exception Ex)
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            ErrorMessage = SharedResource.Format("Error creating article: {0}", Ex.Message);
            return Page();
        }
    }

    /// <summary>
    /// Saves an edit and invalidates cached references after a replacement upload commits.
    /// </summary>
    /// <param name="CurrentUserId">The ID of the current user.</param>
    /// <param name="CancellationToken">The cancellation token.</param>
    /// <returns>A redirect to the updated article or a page with errors.</returns>
    private async Task<IActionResult> HandleEditAsync(Guid CurrentUserId, CancellationToken CancellationToken)
    {
        if (UploadedFile is null || UploadedFile.Length == 0)
        {
            try
            {
                ArticleRevisionUpdateCommand Command = new(
                    OriginalUrlSlug: OriginalUrlSlug,
                    NewUrlSlug: UrlSlug!,
                    SiteId: SiteId,
                    Culture: Culture,
                    Title: Title,
                    DisplayTitle: DisplayTitle,
                    Type: SelectedType,
                    CanonicalFileId: null,
                    Text: ArticleText,
                    RevisionReason: ResolveRevisionReason("User edit"),
                    CreatedByUserId: CurrentUserId);

                await ArticleRevisionService.UpdateArticleAsync(Command, CancellationToken);
                return await RedirectToSavedArticleAsync(CancellationToken);
            }
            catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.NotFound)
            {
                return NotFound("Article not found.");
            }
            catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Forbidden)
            {
                return Forbid();
            }
            catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind is ArticleRevisionWorkflowFailureKind.Conflict or ArticleRevisionWorkflowFailureKind.Invalid or ArticleRevisionWorkflowFailureKind.Locked)
            {
                ErrorMessage = Ex.Message;
                return Page();
            }
            catch (Exception Ex)
            {
                ErrorMessage = SharedResource.Format("Error updating article: {0}", Ex.Message);
                return Page();
            }
        }

        if (SelectedType == ArticleType.Redirect)
        {
            ErrorMessage = SharedResource.Text("Redirect pages cannot have an attached file.");
            return Page();
        }

        if (!FileUploadStorageService.CanStageUpload(UploadedFile, out string ValidationError))
        {
            ErrorMessage = ValidationError;
            return Page();
        }

        ArticleRevisionsBySlugSpec Spec = new(OriginalUrlSlug, IsCurrent: true);
        ArticleRevision? CurrentArticle = await Context.EditionArticles
            .AsNoTracking()
            .WithSpecification(Spec)
            .FirstOrDefaultAsync(CancellationToken);

        if (CurrentArticle is null)
        {
            return NotFound("Article not found.");
        }

        // This path writes its own revision, so it enforces the user-page rule itself: a user page never
        // becomes a file article, whoever submits the form.
        if (ArticleRevisionService.IsUserPageSlug(CurrentArticle.UrlSlug))
        {
            ErrorMessage = SharedResource.Text("User home pages cannot have an attached file.");
            return Page();
        }

        Guid TargetCanonicalFileId = CurrentArticle.CanonicalFileId ?? Guid.NewGuid();
        StagedFileUpload? StagedUpload = null;
        FileRevision? CreatedFileRevision = null;

        try
        {
            StagedUpload = await FileUploadStorageService.StageUploadedFileAsync(UploadedFile, SiteId, TargetCanonicalFileId, CancellationToken);
        }
        catch (Exception Ex) when (Ex is not OperationCanceledException)
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            ErrorMessage = SharedResource.Format("Error uploading file: {0}", Ex.Message);
            return Page();
        }

        try
        {
            IExecutionStrategy Strategy = Context.Database.CreateExecutionStrategy();

            await Strategy.ExecuteAsync(async CT =>
            {
                await using IDbContextTransaction Transaction = await Context.Database.BeginTransactionAsync(CT);

                ArticleRevisionsBySlugSpec InsideSpec = new(OriginalUrlSlug, IsCurrent: true);
                ArticleRevision? ArticleToUpdate = await Context.EditionArticles
                    .WithSpecification(InsideSpec)
                    .FirstOrDefaultAsync(CT);

                if (ArticleToUpdate is null)
                {
                    await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
                    throw new InvalidOperationException("Article not found.");
                }

                await ArticleLockRules.EnsureMayEditAsync(Context, ArticleToUpdate.CanonicalArticleId, CurrentUserId, CT);

                if (!OriginalUrlSlug.Equals(UrlSlug, StringComparison.OrdinalIgnoreCase))
                {
                    ArticleRevisionsBySlugSpec ConflictSpec = new(UrlSlug!, IsCurrent: true);
                    ArticleRevision? ConflictArticle = await Context.EditionArticles
                        .AsNoTracking()
                        .WithSpecification(ConflictSpec)
                        .FirstOrDefaultAsync(CT);

                    if (ConflictArticle is not null)
                    {
                        await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
                        throw new InvalidOperationException("An article with this URL slug already exists.");
                    }
                }

                FileRevision? CurrentFile = await Context.FileRevisions
                    .Where(f => f.CanonicalFileId == TargetCanonicalFileId && f.IsCurrent == true)
                    .FirstOrDefaultAsync(CT);

                string? PreservedSource = CurrentFile?.Source;

                if (CurrentFile is not null)
                {
                    if ((CurrentFile.Type == FileType.Video) != (StagedUpload.Type == FileType.Video))
                    {
                        throw new VideoUploadException("Replace the file with the same media type. Create a new File article for a different type.");
                    }
                    CurrentFile.IsCurrent = false;
                    Context.FileRevisions.Update(CurrentFile);
                }

                FileRevision NewFile = new()
                {
                    CanonicalFileId = TargetCanonicalFileId,
                    StagingUploadId = StagedUpload.StagingUploadId,
                    Type = StagedUpload.Type,
                    Filename = StagedUpload.OriginalFileName,
                    MimeType = StagedUpload.ContentType,
                    FileSizeBytes = StagedUpload.FileSizeBytes,
                    ImageWidthPixels = StagedUpload.ImageWidthPixels > 0 ? StagedUpload.ImageWidthPixels : null,
                    ImageHeightPixels = StagedUpload.ImageHeightPixels > 0 ? StagedUpload.ImageHeightPixels : null,
                    Source = PreservedSource,
                    RevisionReason = "Uploaded new file version",
                    SourceAndRevisionReasonCulture = Culture,
                    CreatedByUserId = CurrentUserId,
                    DateCreated = DateTimeOffset.UtcNow,
                    IsCurrent = true
                };

                Context.FileRevisions.Add(NewFile);
                CreatedFileRevision = NewFile;

                ArticleToUpdate.IsCurrent = false;
                Context.ArticleRevisions.Update(ArticleToUpdate);

                ArticleRevision NewArticleRevision = new()
                {
                    CanonicalArticleId = ArticleToUpdate.CanonicalArticleId,
                    SiteId = SiteId,
                    Culture = Culture,
                    Title = Title,
                    DisplayTitle = DisplayTitle,
                    UrlSlug = UrlSlug!,
                    Type = SelectedType,
                    CanonicalFileId = TargetCanonicalFileId,
                    Text = ArticleText,
                    RevisionReason = ResolveRevisionReason("Updated image file and article"),
                    CreatedByUserId = CurrentUserId,
                    DateCreated = DateTimeOffset.UtcNow,
                    IsCurrent = true
                };

                Context.ArticleRevisions.Add(NewArticleRevision);

                await Context.SaveChangesAsync(CT);
                await Transaction.CommitAsync(CT);
                CacheVersions.Invalidate(SiteId, Culture);
            }, CancellationToken);

            if (StagedUpload is not null && CreatedFileRevision is not null)
            {
                UploadRevisionCommitted = true;
                try
                {
                    FileUploadStorageService.FinalizeStagedUpload(StagedUpload, SiteId, CreatedFileRevision.Id);
                }
                catch (Exception Ex)
                {
                    ErrorMessage = SharedResource.Format("Image revision was created, but the uploaded file is awaiting filesystem recovery: {0}", Ex.Message);
                    return Page();
                }
            }

            return await RedirectToSavedArticleAsync(CancellationToken);
        }
        catch (InvalidOperationException Ex) when (Ex.Message.Contains("URL slug already exists"))
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            ErrorMessage = Ex.Message;
            return Page();
        }
        catch (ArticleRevisionWorkflowException Ex) when (Ex.Kind == ArticleRevisionWorkflowFailureKind.Locked)
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            ErrorMessage = Ex.Message;
            return Page();
        }
        catch (Exception Ex)
        {
            await FileUploadStorageService.CleanupUncommittedUploadAsync(StagedUpload, CancellationToken);
            ErrorMessage = SharedResource.Format("Error updating article: {0}", Ex.Message);
            return Page();
        }
    }

	/// <summary>Loads the revision actions and file preview without replacing any submitted fields.</summary>
	/// <param name="CurrentArticle">The current revision at the original address.</param>
	/// <param name="CancellationToken">Cancels the history and file lookups.</param>
	/// <returns>A task that completes when the saved article context is ready for display.</returns>
	private async Task PopulateEditStateAsync(ArticleRevision CurrentArticle, CancellationToken CancellationToken)
	{
		SavedArticle = CurrentArticle;
		CanRevert = await Context.ArticleRevisions
			.Where(x => x.CanonicalArticleId == CurrentArticle.CanonicalArticleId && !x.IsCurrent)
			.AnyAsync(CancellationToken);

		if (CurrentArticle.CanonicalFileId.HasValue)
		{
			ExistingFileRevision = await Context.FileRevisions
				.AsNoTracking()
				.Where(f => f.CanonicalFileId == CurrentArticle.CanonicalFileId.Value && f.IsCurrent == true)
				.FirstOrDefaultAsync(CancellationToken);

			if (ExistingFileRevision is not null)
			{
				ExistingFileImageUrl = ImageUrlHelper.BuildImageUrl(SiteId, ExistingFileRevision.CanonicalFileId, ExistingFileRevision.Id, ExistingFileRevision.Filename);
			}
		}
	}

    /// <summary>
    /// Chooses the reason stored on the new article revision: the editor's trimmed summary, or the save path's fixed
    /// reason when the summary is blank. Revision reasons are required, so blank never reaches the database.
    /// </summary>
    /// <param name="FallbackReason">The save path's fixed, untranslated reason, such as "User edit".</param>
    /// <returns>The summary the editor wrote, or <paramref name="FallbackReason"/>.</returns>
    private string ResolveRevisionReason(string FallbackReason)
        => string.IsNullOrWhiteSpace(EditSummary) ? FallbackReason : EditSummary.Trim();

    /// <summary>
    /// Gets the current user's ID from the UserManager.
    /// </summary>
    /// <returns>The current user's ID, or null if not found.</returns>
    private Guid? GetCurrentUserId()
    {
        string? UserIdString = UserManager.GetUserId(User);
        return Guid.TryParse(UserIdString, out Guid ParsedId) ? ParsedId : null;
    }
}

