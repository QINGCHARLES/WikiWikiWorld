using Ardalis.Specification.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Lists every discussion subject for a single article and lets signed-in users start a new one.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="UserManager">The user manager.</param>
/// <param name="Mentions">Resolves public usernames for suggestions and preview links.</param>
/// <param name="Notifications">Saves the topic and opening-post mentions together.</param>
/// <param name="Permissions">Decides whether this viewer may read, and start, VIP-only topics.</param>
public sealed class TalkSubjectsModel(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService,
	UserManager<User> UserManager,
	TalkMentions Mentions,
	NotificationService Notifications,
	PermissionService Permissions) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Gets or sets the article slug captured from the URL rewrite.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string ArticleSlug { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets the new-subject form input.
	/// </summary>
	[BindProperty]
	public NewSubjectInput Input { get; set; } = new();

	/// <summary>
	/// Gets the resolved current revision of the article hosting these subjects.
	/// </summary>
	public ArticleRevision? Article { get; private set; }

	/// <summary>
	/// Gets pinned topics first, then the remaining topics by creation time.
	/// </summary>
	public IReadOnlyList<SubjectRow> Subjects { get; private set; } = [];

	/// <summary>
	/// Whether this viewer holds <see cref="Permission.ViewRestrictedTalk"/>: VIP-only topics are listed in full, not
	/// redacted, and the new-topic form offers to start one. Set by every handler that renders the page.
	/// </summary>
	public bool MayViewRestricted { get; private set; }

	/// <summary>Number of topics with no replies, including those whose replies have all been removed.</summary>
	public int UnansweredCount => Subjects.Count(s => s.ReplyCount == 0);

	/// <summary>
	/// Gets the lookup of author <see cref="User"/> records keyed by user id.
	/// </summary>
	public IReadOnlyDictionary<Guid, User> Authors { get; private set; } = new Dictionary<Guid, User>();

	/// <summary>
	/// Gets the canonical article path (used for breadcrumbs).
	/// </summary>
	public string ArticlePath => Article is null ? string.Empty : ArticleUrlHelper.BuildArticlePath(Article);

	/// <summary>
	/// Gets the canonical path of the talk list page itself.
	/// </summary>
	public string TalkPath => Article is null ? string.Empty : ArticleUrlHelper.BuildRelativePath(Article, "talk");

	/// <summary>
	/// Gets the absolute canonical URL of the talk list page, or <see langword="null"/> when the page has no indexable discussions.
	/// </summary>
	public string? CanonicalUrl => Subjects.Any(s => s.PostCount > 0 && !s.IsRestricted) && !string.IsNullOrEmpty(TalkPath)
		? $"{Request.Scheme}://{Request.Host}{TalkPath}"
		: null;

	/// <summary>
	/// Handles the GET request to list discussion subjects.
	/// </summary>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The page or a not-found result.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		IActionResult? Failure = await LoadArticleAsync(CancellationToken);
		if (Failure is not null)
		{
			return Failure;
		}

		await LoadSubjectsAsync(CancellationToken);
		return Page();
	}

	/// <summary>Suggests public handles for the signed-in topic and reply editors.</summary>
	/// <param name="Prefix">Text after the current at sign.</param>
	/// <param name="CancellationToken">Cancels obsolete lookups while the writer types.</param>
	/// <returns>Only public usernames, or an authentication error.</returns>
	public async Task<IActionResult> OnGetMentionsAsync(string? Prefix, CancellationToken CancellationToken)
	{
		Response.Headers.CacheControl = "private, no-store";
		if (User.Identity?.IsAuthenticated != true || !Guid.TryParse(UserManager.GetUserId(User), out Guid AuthorId))
			return Unauthorized();

		return new JsonResult(await Mentions.SuggestAsync(Prefix ?? string.Empty, AuthorId, CancellationToken));
	}

	/// <summary>Previews a signed-in contributor’s topic or reply without saving a post or alerting anyone.</summary>
	/// <param name="Message">Unpublished message in the discussion Markdown dialect.</param>
	/// <param name="CancellationToken">Cancels the profile link lookup.</param>
	/// <returns>Sanitized HTML in JSON, or an error for anonymous, empty or oversized requests.</returns>
	public async Task<IActionResult> OnPostPreviewAsync([FromForm] string? Message, CancellationToken CancellationToken)
	{
		if (User.Identity?.IsAuthenticated != true)
			return Unauthorized();

		if (string.IsNullOrWhiteSpace(Message) || Message.Length > 10_000)
			return BadRequest();

		return new JsonResult((await Mentions.RenderAsync([Message.Trim()], CancellationToken))[0]);
	}

	/// <summary>
	/// Creates the topic and opening post with any eligible mention notifications.
	/// </summary>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>A redirect to the new subject thread, the same page with validation errors, or a challenge.</returns>
	public async Task<IActionResult> OnPostNewSubjectAsync(CancellationToken CancellationToken)
	{
		if (!User.Identity?.IsAuthenticated ?? true)
		{
			return Challenge();
		}

		IActionResult? Failure = await LoadArticleAsync(CancellationToken);
		if (Failure is not null)
		{
			return Failure;
		}

		if (!ModelState.IsValid)
		{
			await LoadSubjectsAsync(CancellationToken);
			return Page();
		}

		User? CurrentUser = await UserManager.GetUserAsync(User);
		if (CurrentUser is null)
		{
			return Challenge();
		}

		if (Input.VipOnly && !MayViewRestricted)
		{
			return Forbid();
		}

		string SubjectSlug = await GenerateUniqueSubjectSlugAsync(Article!.CanonicalArticleId, Input.Subject, CancellationToken);
		DateTimeOffset Now = DateTimeOffset.UtcNow;

		ArticleTalkSubject NewSubject = new()
		{
			SiteId = SiteId,
			CanonicalArticleId = Article!.CanonicalArticleId,
			Subject = Input.Subject.Trim(),
			UrlSlug = SubjectSlug,
			CreatedByUserId = CurrentUser.Id,
			DateCreated = Now,
			DateRestricted = Input.VipOnly ? Now : null,
			RestrictedByUserId = Input.VipOnly ? CurrentUser.Id : null,
		};

		// Save the opening post and its topic together so the list always has a preview.
		NewSubject.ArticleTalkSubjectPosts.Add(new()
		{
			Text = Input.Text.Trim(),
			CreatedByUserId = CurrentUser.Id,
			DateCreated = Now,
		});
		await Notifications.SaveTopicAsync(NewSubject, Article.Culture, CancellationToken);

		return Redirect(ArticleUrlHelper.BuildRelativePath(Article!, $"talk/{SubjectSlug}"));
	}

	/// <summary>Resolves the current article from the URL and the viewer's access to VIP-only topics.</summary>
	/// <param name="CancellationToken">Cancels the article and role lookups.</param>
	/// <returns>Null when the article exists, otherwise the failure to return.</returns>
	private async Task<IActionResult?> LoadArticleAsync(CancellationToken CancellationToken)
	{
		if (SiteId < 1 || string.IsNullOrWhiteSpace(Culture) || string.IsNullOrWhiteSpace(ArticleSlug))
		{
			return BadRequest("Invalid parameters.");
		}

		string LookupSlug = ArticleUrlHelper.NormalizeLookupSlug(ArticleSlug);
		ArticleRevisionsBySlugSpec Spec = new(LookupSlug, IsCurrent: true);
		Article = await Context.EditionArticles.WithSpecification(Spec).AsNoTracking().FirstOrDefaultAsync(CancellationToken);

		if (Article is null)
		{
			return NotFound();
		}

		MayViewRestricted = await Permissions.HasPermissionAsync(User, Permission.ViewRestrictedTalk, CancellationToken);
		return null;
	}

	/// <summary>
	/// Loads the topic index and a bounded opening excerpt without fetching reply bodies. VIP-only topics are redacted
	/// unless the viewer has <see cref="MayViewRestricted"/>. Search indexing considers only topics everyone can read.
	/// </summary>
	/// <param name="CancellationToken">Cancels the topic and contributor lookups.</param>
	/// <returns>Completion after the rows and their author lookup have been populated.</returns>
	private async Task LoadSubjectsAsync(CancellationToken CancellationToken)
	{
		if (Article is null)
		{
			return;
		}

		Guid CanonicalArticleId = Article.CanonicalArticleId;
		bool IncludeRestricted = MayViewRestricted;

		List<SubjectRow> Rows = await Context.ArticleTalkSubjects
			.AsNoTracking()
			.Where(s => s.CanonicalArticleId == CanonicalArticleId && s.DateDeleted == null)
			.OrderByDescending(s => s.DatePinned)
			.ThenByDescending(s => s.DateCreated)
			.ThenByDescending(s => s.Id)
			.Select(s => new SubjectRow
			{
				Id = s.Id,
				Subject = s.Subject,
				UrlSlug = s.UrlSlug,
				CreatedByUserId = s.CreatedByUserId,
				DateCreated = s.DateCreated,
				IsPinned = s.DatePinned != null,
				IsRestricted = s.DateRestricted != null,
				Excerpt = IncludeRestricted || s.DateRestricted == null
					? s.ArticleTalkSubjectPosts.OrderBy(p => p.DateCreated).ThenBy(p => p.Id)
						.Select(p => p.Text.Substring(0, 300)).FirstOrDefault() ?? string.Empty
					: string.Empty,
				PostCount = s.ArticleTalkSubjectPosts.Count,
			})
			.ToListAsync(CancellationToken);

		Subjects = IncludeRestricted ? Rows : [.. Rows.Select(r => r.IsRestricted ? r.Redact() : r)];
		AllowSearchEngineIndexingOfPage = Rows.Any(s => s.PostCount > 0 && !s.IsRestricted) && Request.Query.Count == 0;

		List<Guid> AuthorIds = [.. Rows.Select(r => r.CreatedByUserId).Distinct()];
		if (AuthorIds.Count == 0)
		{
			Authors = new Dictionary<Guid, User>();
			return;
		}

		UserByIdsSpec UserSpec = new(AuthorIds);
		List<User> Users = await Context.Users.WithSpecification(UserSpec).ToListAsync(CancellationToken);
		Authors = Users.ToDictionary(U => U.Id);
	}

	private async Task<string> GenerateUniqueSubjectSlugAsync(Guid CanonicalArticleId, string Subject, CancellationToken CancellationToken)
	{
		string BaseSlug = SlugHelper.GenerateSlug(Subject);
		if (string.IsNullOrWhiteSpace(BaseSlug))
		{
			BaseSlug = "subject";
		}

		HashSet<string> Existing = [.. await Context.ArticleTalkSubjects
			.AsNoTracking()
			.Where(s => s.CanonicalArticleId == CanonicalArticleId && s.UrlSlug.StartsWith(BaseSlug))
			.Select(s => s.UrlSlug)
			.ToListAsync(CancellationToken)];

		if (!Existing.Contains(BaseSlug))
		{
			return BaseSlug;
		}

		for (int Suffix = 2; Suffix < int.MaxValue; Suffix++)
		{
			string Candidate = $"{BaseSlug}-{Suffix}";
			if (!Existing.Contains(Candidate))
			{
				return Candidate;
			}
		}

		throw new InvalidOperationException("Unable to generate a unique subject slug.");
	}

	/// <summary>
	/// Inbound form payload for creating a new talk subject.
	/// </summary>
	public sealed class NewSubjectInput
	{
		/// <summary>
		/// Gets or sets the human-readable subject title.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[StringLength(150, MinimumLength = 1, ErrorMessage = "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}.")]
		[Display(Name = "Subject")]
		public string Subject { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets the body of the initial (root) post.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[StringLength(10_000, MinimumLength = 1, ErrorMessage = "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}.")]
		[Display(Name = "Text")]
		public string Text { get; set; } = string.Empty;

		/// <summary>
		/// Gets or sets whether the new topic is VIP-only from the start. Only offered to, and only accepted from, viewers
		/// holding <see cref="Permission.ViewRestrictedTalk"/>.
		/// </summary>
		public bool VipOnly { get; set; }
	}

	/// <summary>
	/// Projection used to render one row in the subject list.
	/// </summary>
	public sealed record class SubjectRow
	{
		/// <summary>Gets the subject database identifier.</summary>
		public int Id { get; init; }

		/// <summary>Gets the displayed subject title.</summary>
		public required string Subject { get; init; }

		/// <summary>Gets the URL slug used to open the subject thread.</summary>
		public required string UrlSlug { get; init; }

		/// <summary>Gets the user identifier of the subject's creator.</summary>
		public Guid CreatedByUserId { get; init; }

		/// <summary>Gets the UTC creation timestamp.</summary>
		public DateTimeOffset DateCreated { get; init; }

		/// <summary>Gets the count of non-deleted posts inside the subject.</summary>
		public int PostCount { get; init; }

		/// <summary>Number of visible posts after the opening message.</summary>
		public int ReplyCount => Math.Max(0, PostCount - 1);

		/// <summary>Whether the topic should display its moderation badge.</summary>
		public bool IsPinned { get; init; }

		/// <summary>Whether the topic is VIP-only, so the row shows its badge.</summary>
		public bool IsRestricted { get; init; }

		/// <summary>Beginning of the first visible post, in the author's Markdown.</summary>
		public required string Excerpt { get; init; }

		/// <summary>
		/// Approximate width of each title word, in Latin characters, when this viewer may not read the topic. Null for a
		/// readable topic.
		/// </summary>
		public IReadOnlyList<int>? RedactedWordWidths { get; init; }

		/// <summary>
		/// Removes everything that reveals what the topic says. The slug goes too, because it spells out the title.
		/// </summary>
		/// <returns>A copy that keeps only the title's word widths beside the author, date, badges and reply count.</returns>
		public SubjectRow Redact() => this with
		{
			Subject = string.Empty,
			UrlSlug = string.Empty,
			Excerpt = string.Empty,
			RedactedWordWidths = [.. Subject.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(MeasureWord)],
		};

		/// <summary>Estimates a word's printed width, so its bar is about as long as the word it replaces.</summary>
		/// <param name="Word">One word of the title.</param>
		/// <returns>Visible characters, counting full-width East Asian characters and emoji as two.</returns>
		private static int MeasureWord(string Word)
		{
			int Width = 0;
			TextElementEnumerator Characters = StringInfo.GetTextElementEnumerator(Word);
			while (Characters.MoveNext())
			{
				// U+2E80 is where the CJK blocks begin; emoji outside the basic plane start with a surrogate, which is higher.
				Width += Characters.GetTextElement()[0] >= '\u2E80' ? 2 : 1;
			}

			return Width;
		}
	}
}
