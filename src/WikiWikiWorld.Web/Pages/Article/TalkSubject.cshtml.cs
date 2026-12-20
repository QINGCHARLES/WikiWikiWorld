using Ardalis.Specification.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Infrastructure;

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// Renders a single discussion subject for an article (Reddit-style nested posts) and accepts new replies.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
/// <param name="UserManager">The user manager.</param>
/// <param name="Mentions">Renders restricted discussion Markdown with account links across the whole thread.</param>
/// <param name="Permissions">Checks current moderation rights for both the control and its handler.</param>
/// <param name="Notifications">Commits the reply and eligible inbox receipt together.</param>
public sealed class TalkSubjectModel(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService,
	UserManager<User> UserManager,
	TalkMentions Mentions,
	PermissionService Permissions,
	NotificationService Notifications) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Maximum indent depth before child posts collapse inside a &lt;details&gt; element.
	/// </summary>
	public const int CollapseDepth = 5;

	/// <summary>
	/// Gets or sets the article slug captured from the URL rewrite.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string ArticleSlug { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets the subject slug captured from the URL rewrite.
	/// </summary>
	[BindProperty(SupportsGet = true)]
	public string SubjectSlug { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets the reply form input.
	/// </summary>
	[BindProperty]
	public ReplyInput Input { get; set; } = new();

	/// <summary>
	/// Gets the resolved current revision of the article hosting this subject.
	/// </summary>
	public ArticleRevision? Article { get; private set; }

	/// <summary>
	/// Gets the resolved subject entity.
	/// </summary>
	public ArticleTalkSubject? Subject { get; private set; }

	/// <summary>
	/// Gets the root nodes of the post tree.
	/// </summary>
	public IReadOnlyList<PostNode> PostTree { get; private set; } = [];

	/// <summary>Whether this viewer may pin or unpin the current discussion.</summary>
	public bool CanPin { get; private set; }

	/// <summary>Whether this viewer may make the current discussion VIP-only or open it to everyone again.</summary>
	public bool CanRestrict { get; private set; }

	/// <summary>Number of visible posts after the opening message, including nested replies.</summary>
	public int ReplyCount { get; private set; }

	/// <summary>Names the reply recipient after sign-in, validation or a navigation without scripting.</summary>
	public string? ReplyAuthor { get; private set; }

	/// <summary>
	/// Gets the lookup of author <see cref="User"/> records keyed by user id.
	/// </summary>
	public IReadOnlyDictionary<Guid, User> Authors { get; private set; } = new Dictionary<Guid, User>();

	/// <summary>
	/// Gets the canonical article path (used for breadcrumbs).
	/// </summary>
	public string ArticlePath => Article is null ? string.Empty : ArticleUrlHelper.BuildArticlePath(Article);

	/// <summary>
	/// Gets the canonical talk-list path for this article.
	/// </summary>
	public string TalkListPath => Article is null ? string.Empty : ArticleUrlHelper.BuildRelativePath(Article, "talk");

	/// <summary>
	/// Gets the canonical path of this subject thread.
	/// </summary>
	public string SubjectPath => Article is null || Subject is null
		? string.Empty
		: ArticleUrlHelper.BuildRelativePath(Article, $"talk/{Subject.UrlSlug}");

	/// <summary>
	/// Gets the absolute canonical URL of this discussion thread, or <see langword="null"/> when it has no visible posts or
	/// is VIP-only.
	/// </summary>
	public string? CanonicalUrl => PostTree.Count > 0 && Subject?.DateRestricted is null && !string.IsNullOrEmpty(SubjectPath)
		? $"{Request.Scheme}://{Request.Host}{SubjectPath}"
		: null;

	/// <summary>
	/// Displays a discussion and optionally targets a reply when navigating without JavaScript.
	/// </summary>
	/// <param name="ReplyTo">A post identifier from this thread, or null for a general reply.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The page or a not-found result.</returns>
	public async Task<IActionResult> OnGetAsync(int? ReplyTo, CancellationToken CancellationToken)
	{
		IActionResult? Failure = await LoadArticleAndSubjectAsync(CancellationToken);
		if (Failure is not null)
		{
			return Failure;
		}

		Input.ParentTalkSubjectPostId = ReplyTo;
		await LoadPostTreeAsync(CancellationToken);
		return Page();
	}

	/// <summary>Sets the requested pin state on the topic resolved within this site and article.</summary>
	/// <param name="Pinned">True to pin, false to return the topic to chronological order.</param>
	/// <param name="CancellationToken">Cancels authorization, lookup and update.</param>
	/// <returns>The thread after the change, or an authorization or lookup failure.</returns>
	public async Task<IActionResult> OnPostPinAsync([FromForm] bool? Pinned, CancellationToken CancellationToken)
	{
		if (PermissionService.GetUserId(User) is not Guid Actor ||
			!await Permissions.HasPermissionAsync(User, Permission.PinTalkTopics, CancellationToken))
			return Forbid();

		if (Pinned is null)
			return BadRequest();

		IActionResult? Failure = await LoadArticleAndSubjectAsync(CancellationToken);
		if (Failure is not null)
			return Failure;

		ArticleTalkSubject Topic = Subject!;
		if (Topic.DatePinned.HasValue != Pinned.Value)
		{
			Context.Attach(Topic);
			Topic.DatePinned = Pinned.Value ? DateTimeOffset.UtcNow : null;
			Topic.PinnedByUserId = Pinned.Value ? Actor : null;
			await Context.SaveChangesAsync(CancellationToken);
		}

		return Redirect(SubjectPath);
	}

	/// <summary>Makes the topic VIP-only or opens it to everyone, for holders of <see cref="Permission.RestrictTalkTopics"/>.</summary>
	/// <param name="Restricted">True to make the topic VIP-only, false to open it to everyone.</param>
	/// <param name="CancellationToken">Cancels authorization, lookup and update.</param>
	/// <returns>The thread after the change, or an authorization or lookup failure.</returns>
	public async Task<IActionResult> OnPostRestrictAsync([FromForm] bool? Restricted, CancellationToken CancellationToken)
	{
		if (PermissionService.GetUserId(User) is not Guid Actor ||
			!await Permissions.HasPermissionAsync(User, Permission.RestrictTalkTopics, CancellationToken))
			return Forbid();

		if (Restricted is null)
			return BadRequest();

		IActionResult? Failure = await LoadArticleAndSubjectAsync(CancellationToken);
		if (Failure is not null)
			return Failure;

		ArticleTalkSubject Topic = Subject!;
		if (Topic.DateRestricted.HasValue != Restricted.Value)
		{
			Context.Attach(Topic);
			Topic.DateRestricted = Restricted.Value ? DateTimeOffset.UtcNow : null;
			Topic.RestrictedByUserId = Restricted.Value ? Actor : null;
			await Context.SaveChangesAsync(CancellationToken);
		}

		return Redirect(SubjectPath);
	}

	/// <summary>
	/// Saves a general or nested reply with eligible reply and mention notifications.
	/// </summary>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The post anchor, validation errors, a challenge or a refusal for an unavailable topic or parent.</returns>
	public async Task<IActionResult> OnPostReplyAsync(CancellationToken CancellationToken)
	{
		if (!User.Identity?.IsAuthenticated ?? true)
		{
			return Challenge();
		}

		IActionResult? Failure = await LoadArticleAndSubjectAsync(CancellationToken);
		if (Failure is not null)
		{
			return Failure;
		}

		if (!ModelState.IsValid)
		{
			await LoadPostTreeAsync(CancellationToken);
			return Page();
		}

		User? CurrentUser = await UserManager.GetUserAsync(User);
		if (CurrentUser is null)
		{
			return Challenge();
		}

		ArticleTalkSubjectPost NewPost = new()
		{
			ArticleTalkSubjectId = Subject!.Id,
			ParentTalkSubjectPostId = Input.ParentTalkSubjectPostId,
			Text = Input.Text.Trim(),
			HasBeenEdited = false,
			CreatedByUserId = CurrentUser.Id,
			DateCreated = DateTimeOffset.UtcNow,
		};

		if (!await Notifications.SaveReplyAsync(Subject, Article!.Culture, NewPost, CancellationToken))
			return NotFound();

		string Redirected = $"{SubjectPath}#post-{NewPost.Id}";
		return Redirect(Redirected);
	}

	/// <summary>
	/// Resolves the article and topic from the URL. A VIP-only topic is reported missing to viewers without
	/// <see cref="Permission.ViewRestrictedTalk"/>, so every handler that loads through here refuses them alike.
	/// </summary>
	/// <param name="CancellationToken">Cancels the lookups.</param>
	/// <returns>Null when both resolve and the viewer may see the topic, otherwise the failure to return.</returns>
	private async Task<IActionResult?> LoadArticleAndSubjectAsync(CancellationToken CancellationToken)
	{
		if (SiteId < 1 || string.IsNullOrWhiteSpace(Culture) || string.IsNullOrWhiteSpace(ArticleSlug) || string.IsNullOrWhiteSpace(SubjectSlug))
		{
			return BadRequest("Invalid parameters.");
		}

		string LookupSlug = ArticleUrlHelper.NormalizeLookupSlug(ArticleSlug);
		ArticleRevisionsBySlugSpec ArticleSpec = new(LookupSlug, IsCurrent: true);
		Article = await Context.EditionArticles.WithSpecification(ArticleSpec).AsNoTracking().FirstOrDefaultAsync(CancellationToken);

		if (Article is null)
		{
			return NotFound();
		}

		ArticleTalkSubjectBySlugSpec SubjectSpec = new(Article.CanonicalArticleId, SubjectSlug);
		Subject = await Context.ArticleTalkSubjects.WithSpecification(SubjectSpec).AsNoTracking().FirstOrDefaultAsync(CancellationToken);

		if (Subject is null ||
			(Subject.DateRestricted is not null && !await Permissions.HasPermissionAsync(User, Permission.ViewRestrictedTalk, CancellationToken)))
		{
			Subject = null;
			return NotFound();
		}

		return null;
	}

	/// <summary>Renders linked mentions in one batch and builds the ordered tree, contributors and viewer controls.</summary>
	/// <param name="CancellationToken">Cancels database reads when the request ends.</param>
	/// <returns>Completion after all visible posts are rendered and associated with their parents.</returns>
	private async Task LoadPostTreeAsync(CancellationToken CancellationToken)
	{
		if (Subject is null)
		{
			return;
		}

		CanPin = await Permissions.HasPermissionAsync(User, Permission.PinTalkTopics, CancellationToken);
		CanRestrict = await Permissions.HasPermissionAsync(User, Permission.RestrictTalkTopics, CancellationToken);
		int SubjectId = Subject.Id;
		List<ArticleTalkSubjectPost> Posts = await Context.ArticleTalkSubjectPosts
			.AsNoTracking()
			.Where(P => P.ArticleTalkSubjectId == SubjectId && P.DateDeleted == null)
			.OrderBy(P => P.DateCreated)
			.ThenBy(P => P.Id)
			.ToListAsync(CancellationToken);

		ReplyCount = Math.Max(0, Posts.Count - 1);
		IReadOnlyList<string> Bodies = await Mentions.RenderAsync(Posts.Select(p => p.Text), CancellationToken);
		Dictionary<int, PostNode> Nodes = new(Posts.Count);
		for (int i = 0; i < Posts.Count; i++)
		{
			ArticleTalkSubjectPost Post = Posts[i];
			Nodes[Post.Id] = new PostNode
			{
				Id = Post.Id,
				ParentTalkSubjectPostId = Post.ParentTalkSubjectPostId,
				Html = Bodies[i],
				CreatedByUserId = Post.CreatedByUserId,
				DateCreated = Post.DateCreated,
				HasBeenEdited = Post.HasBeenEdited,
				DateModified = Post.DateModified,
			};
		}

		List<PostNode> Roots = [];
		foreach (PostNode Node in Nodes.Values)
		{
			if (Node.ParentTalkSubjectPostId is int ParentId && Nodes.TryGetValue(ParentId, out PostNode? Parent))
			{
				Parent.Children.Add(Node);
			}
			else
			{
				Roots.Add(Node);
			}
		}

		PostTree = Roots;
		AllowSearchEngineIndexingOfPage = Roots.Count > 0 && Request.Query.Count == 0 && Subject.DateRestricted is null;

		List<Guid> AuthorIds = [.. Posts.Select(P => P.CreatedByUserId).Append(Subject.CreatedByUserId).Distinct()];
		UserByIdsSpec UserSpec = new(AuthorIds);
		List<User> Users = await Context.Users.WithSpecification(UserSpec).ToListAsync(CancellationToken);
		Authors = Users.ToDictionary(U => U.Id);

		if (Input.ParentTalkSubjectPostId is int Target && Nodes.TryGetValue(Target, out PostNode? Recipient))
		{
			ReplyAuthor = Authors.GetValueOrDefault(Recipient.CreatedByUserId)?.UserName;
		}
	}

	/// <summary>
	/// Inbound form payload for a new reply.
	/// </summary>
	public sealed class ReplyInput
	{
		/// <summary>
		/// Gets or sets the parent post id, or <see langword="null"/> for a top-level reply to the subject.
		/// </summary>
		public int? ParentTalkSubjectPostId { get; set; }

		/// <summary>
		/// Gets or sets the body of the new reply.
		/// </summary>
		[Required(ErrorMessage = "The {0} field is required.")]
		[StringLength(10_000, MinimumLength = 1, ErrorMessage = "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}.")]
		[Display(Name = "Text")]
		public string Text { get; set; } = string.Empty;
	}

	/// <summary>
	/// In-memory node for rendering the post tree.
	/// </summary>
	public sealed class PostNode
	{
		/// <summary>Gets the post identifier.</summary>
		public int Id { get; init; }

		/// <summary>Gets the parent post identifier, or null for roots.</summary>
		public int? ParentTalkSubjectPostId { get; init; }

		/// <summary>Gets the rendered HTML body.</summary>
		public required string Html { get; init; }

		/// <summary>Gets the author user id.</summary>
		public Guid CreatedByUserId { get; init; }

		/// <summary>Gets the UTC creation timestamp.</summary>
		public DateTimeOffset DateCreated { get; init; }

		/// <summary>Gets a value indicating whether the post has been edited.</summary>
		public bool HasBeenEdited { get; init; }

		/// <summary>Gets the UTC last-modified timestamp, if edited.</summary>
		public DateTimeOffset? DateModified { get; init; }

		/// <summary>Gets the ordered list of child posts.</summary>
		public List<PostNode> Children { get; } = [];
	}
}
