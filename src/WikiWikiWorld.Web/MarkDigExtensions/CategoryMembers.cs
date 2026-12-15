using Markdig;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Net;
using System.Text.RegularExpressions;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// Lists the members of the category whose page contains <c>{{CategoryMembers}}</c>, looked up by the page's own slug.
/// <c>{{CategoryMembers SkipLinked}}</c> lists only the members the page does not already link, so an editor can
/// hand-list some members in sections and let the marker list the rest.
/// </summary>
/// <remarks>
/// See <c>doc/category-members.md</c>. A category with members but no written page is shown as an automatic page whose
/// whole text is <see cref="Marker"/> (see <see cref="BuildAutomaticPage"/>).
/// </remarks>
public sealed partial class CategoryMembersExtension : IMarkdownExtension
{
	/// <summary>The marker that lists every member, under its own "Articles in this category" heading.</summary>
	public const string Marker = "{{CategoryMembers}}";

	/// <summary>The marker that lists only the members not linked anywhere else on the page, with no heading of its own.</summary>
	public const string SkipLinkedMarker = "{{CategoryMembers SkipLinked}}";

	/// <summary>The namespace prefix of category page slugs, removed to get the category's identity.</summary>
	public const string SlugPrefix = "category:";

	/// <summary>The number of members listed per page of a long category.</summary>
	private const int PageSize = 100;

	/// <summary>How many members' texts are read to find the label an automatic page uses as its title.</summary>
	private const int LabelSampleSize = 10;

	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline) => Pipeline.BlockParsers.Add(new CategoryMembersParser());

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer Html) Html.ObjectRenderers.Add(new CategoryMembersRenderer());
	}

	/// <summary>
	/// Gets the category identity a page slug stands for: <c>category:fashion-magazines</c> becomes
	/// <c>fashion-magazines</c>. Older Category-type pages stored with a bare slug are their own identity.
	/// </summary>
	/// <param name="UrlSlug">The category page's stored slug.</param>
	/// <returns>The slug that <c>{{Category}}</c> references index memberships under.</returns>
	public static string CategorySlugOf(string UrlSlug) =>
		UrlSlug.StartsWith(SlugPrefix, StringComparison.OrdinalIgnoreCase) ? UrlSlug[SlugPrefix.Length..] : UrlSlug;

	/// <summary>
	/// Builds the query for a category's current, non-deleted members on one site and language. Every member lookup
	/// (the list, its count, the automatic page and the save warning) composes on this one parameterized query.
	/// </summary>
	/// <param name="Context">The request database context.</param>
	/// <param name="CategorySlug">The category identity, without the <c>category:</c> prefix.</param>
	/// <param name="SiteId">Required site scope.</param>
	/// <param name="Culture">Required language scope.</param>
	/// <returns>An unordered, composable query of member titles and routing metadata.</returns>
	public static IQueryable<CategoryMemberLink> QueryMembers(WikiWikiWorldDbContext Context, string CategorySlug, int SiteId, string Culture)
	{
		// SQLite reordered LINQ joins to scan the site's revisions first. CROSS JOIN fixes
		// the lookup order: category index, then revision primary key. Scope is explicit.
		// Named parameters avoid collisions with EF's generated paging parameter names.
		SqliteParameter SlugParameter = new("CategorySlug", CategorySlug);
		SqliteParameter SiteParameter = new("CategorySiteId", SiteId);
		SqliteParameter CultureParameter = new("CategoryCulture", Culture);
		return Context.Database.SqlQuery<CategoryMemberLink>($"""
			SELECT r.Id, r.Title, r.UrlSlug AS Slug, r.Type
			FROM ArticleCategoryMemberships AS m
			CROSS JOIN ArticleRevisions AS r ON r.Id = m.ArticleRevisionId
			WHERE m.CategorySlug = {SlugParameter} AND r.SiteId = {SiteParameter} AND r.Culture = {CultureParameter}
			  AND r.IsCurrent = 1 AND r.DateDeleted IS NULL
			""");
	}

	/// <summary>Counts a category's current members on one site and language.</summary>
	/// <param name="Context">The request database context.</param>
	/// <param name="CategorySlug">The category identity, without the <c>category:</c> prefix.</param>
	/// <param name="SiteId">Required site scope.</param>
	/// <param name="Culture">Required language scope.</param>
	/// <param name="CancellationToken">Request cancellation.</param>
	/// <returns>A task whose result is the number of members; zero for a category nothing references.</returns>
	public static Task<int> CountMembersAsync(WikiWikiWorldDbContext Context, string CategorySlug, int SiteId, string Culture,
		CancellationToken CancellationToken) => QueryMembers(Context, CategorySlug, SiteId, Culture).CountAsync(CancellationToken);

	/// <summary>
	/// Loads one ordered page of members for every marker in a category page, only when a marker is present. Plain
	/// markers share one result; <see cref="SkipLinkedMarker"/> markers share another that leaves out every member the
	/// page links (see <see cref="FindLinkedSlugs"/>). Both are filtered before counting and paging, so pages stay full.
	/// </summary>
	/// <param name="Document">Parsed article source.</param>
	/// <param name="Context">The request database context; the query explicitly applies site, culture, and visibility scope.</param>
	/// <param name="Revision">The category page whose slug identifies the category.</param>
	/// <param name="SiteId">Required site scope.</param>
	/// <param name="Culture">Required language scope.</param>
	/// <param name="Page">Requested one-based page; invalid ranges are clamped separately for each list.</param>
	/// <param name="CancellationToken">Request cancellation.</param>
	/// <returns>A task completing when every marker holds its loaded page.</returns>
	public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context,
		ArticleRevision Revision, int SiteId, string Culture, int Page, CancellationToken CancellationToken)
	{
		List<CategoryMembersBlock> Blocks = [.. Document.Descendants<CategoryMembersBlock>()];
		if (Blocks.Count == 0 || Revision.Type != ArticleType.Category) return;
		IQueryable<CategoryMemberLink> Members = QueryMembers(Context, CategorySlugOf(Revision.UrlSlug), SiteId, Culture);
		string Path = ArticleUrlHelper.BuildArticlePath(Revision);

		foreach (IGrouping<bool, CategoryMembersBlock> Variant in Blocks.GroupBy(Block => Block.SkipLinked))
		{
			IQueryable<CategoryMemberLink> Query = Members;
			if (Variant.Key)
			{
				// EF sends the list as one JSON parameter (json_each), so the page's link count does not change the SQL.
				List<string> Linked = [.. FindLinkedSlugs(Document)];
				if (Linked.Count > 0) Query = Query.Where(r => !Linked.Contains(r.Slug));
			}
			int Count = await Query.CountAsync(CancellationToken);
			int PageCount = Math.Max(1, (int)Math.Ceiling(Count / (double)PageSize));
			int ClampedPage = Math.Clamp(Page, 1, PageCount);
			List<CategoryMemberLink> Items = await Query.OrderBy(r => r.Title).ThenBy(r => r.Id)
				.Skip((ClampedPage - 1) * PageSize).Take(PageSize).ToListAsync(CancellationToken);
			foreach (CategoryMembersBlock Block in Variant)
			{
				Block.Items = Items;
				Block.Page = ClampedPage;
				Block.PageCount = PageCount;
				Block.Path = Path;
			}
		}
	}

	/// <summary>
	/// Lists the stored slugs of the articles a page links with ordinary root-relative Markdown links, such as
	/// <c>[i-D](/i-d)</c> or <c>[cover](/file:cover-of-i-d-1)</c>. The query and fragment are dropped, the path is
	/// percent-decoded, and a <c>file:</c> prefix is removed as stored slugs omit it.
	/// </summary>
	/// <remarks>
	/// Images, absolute addresses (even to this site), and links that directives generate when rendering do not count,
	/// and neither does an article named without a link. A link to a redirect counts as its redirect's slug, not the
	/// article it leads to. Matching is exact, like article lookups.
	/// </remarks>
	/// <param name="Document">The parsed category page.</param>
	/// <returns>The distinct slugs linked, in no particular order; empty when the page links no articles.</returns>
	public static IReadOnlySet<string> FindLinkedSlugs(MarkdownDocument Document)
	{
		HashSet<string> Slugs = [with(StringComparer.Ordinal)];
		foreach (LinkInline Link in Document.Descendants<LinkInline>())
		{
			string? Url = Link.Url;
			if (Link.IsImage || Url is null || !Url.StartsWith('/') || Url.StartsWith("//", StringComparison.Ordinal)) continue;
			int End = Url.IndexOfAny(['?', '#']);
			string Path = Uri.UnescapeDataString(End < 0 ? Url[1..] : Url[1..End]).TrimEnd('/');
			// A link such as /%20 decodes to blank, which is no article (and which the slug normalizer refuses).
			if (!string.IsNullOrWhiteSpace(Path)) Slugs.Add(ArticleUrlHelper.NormalizeLookupSlug(Path));
		}
		return Slugs;
	}

	/// <summary>
	/// Builds the page shown at <c>/category:&lt;slug&gt;</c> when nobody has written one but the category has
	/// members: an unsaved Category revision whose whole text is <see cref="Marker"/>, rendered like any category page.
	/// </summary>
	/// <param name="UrlSlug">The requested page slug, including <c>category:</c>.</param>
	/// <param name="Title">The page title, from <see cref="FindLabelAsync"/>.</param>
	/// <param name="SiteId">The site being viewed.</param>
	/// <param name="Culture">The language being viewed.</param>
	/// <returns>A revision that exists only for this request; its ID is zero and it must never be saved.</returns>
	public static ArticleRevision BuildAutomaticPage(string UrlSlug, string Title, int SiteId, string Culture) => new()
	{
		SiteId = SiteId, Culture = Culture, Title = Title, UrlSlug = UrlSlug, Type = ArticleType.Category,
		Text = Marker, RevisionReason = string.Empty, IsCurrent = true, DateCreated = DateTimeOffset.UtcNow
	};

	/// <summary>
	/// Finds the label editors use for a category, which memberships do not store: the most common label among the
	/// <c>{{Category}}</c> references to it in its oldest members, the earliest seen winning a tie. Labels differ when
	/// spellings share a slug, such as "Men's magazines" and "Men’s magazines".
	/// </summary>
	/// <param name="Context">The request database context.</param>
	/// <param name="Pipeline">The article pipeline, which parses <c>{{Category}}</c> references.</param>
	/// <param name="CategorySlug">The category identity, without the <c>category:</c> prefix.</param>
	/// <param name="SiteId">Required site scope.</param>
	/// <param name="Culture">Required language scope.</param>
	/// <param name="CancellationToken">Request cancellation.</param>
	/// <returns>A task whose result is the label, or the slug made readable (<see cref="LabelFromSlug"/>) when no
	/// member names it.</returns>
	public static async Task<string> FindLabelAsync(WikiWikiWorldDbContext Context, MarkdownPipeline Pipeline, string CategorySlug,
		int SiteId, string Culture, CancellationToken CancellationToken)
	{
		List<int> Ids = await QueryMembers(Context, CategorySlug, SiteId, Culture).OrderBy(r => r.Id).Take(LabelSampleSize)
			.Select(r => r.Id).ToListAsync(CancellationToken);
		List<string> Texts = await Context.ArticleRevisions.AsNoTracking().Where(r => Ids.Contains(r.Id)).OrderBy(r => r.Id)
			.Select(r => r.Text).ToListAsync(CancellationToken);
		string? Label = Texts
			.SelectMany(Text => CategoryExtension.GetCategories(Markdown.Parse(Text, Pipeline)))
			.Where(Reference => Reference.UrlSlug == CategorySlug)
			.Select((Reference, Order) => (Reference.Title, Order))
			.GroupBy(Reference => Reference.Title, StringComparer.Ordinal)
			.OrderByDescending(Group => Group.Count()).ThenBy(Group => Group.Min(Reference => Reference.Order))
			.Select(Group => Group.Key)
			.FirstOrDefault();
		return Label ?? LabelFromSlug(CategorySlug);
	}

	/// <summary>Makes a slug readable when no label is known: <c>fashion-magazines</c> becomes "Fashion magazines".</summary>
	/// <param name="CategorySlug">The category identity.</param>
	/// <returns>The slug with hyphens as spaces and its first letter capitalized.</returns>
	public static string LabelFromSlug(string CategorySlug)
	{
		string Words = CategorySlug.Replace('-', ' ').Trim();
		return Words.Length == 0 ? CategorySlug : char.ToUpperInvariant(Words[0]) + Words[1..];
	}

	/// <summary>
	/// Finds marker problems visible in the text itself: the old <c>{{CategoryArticles}}</c> name, an option other than
	/// <c>SkipLinked</c>, a marker that is not on its own line (each shows as text), and more than one list on a page.
	/// </summary>
	/// <param name="Prose">The saved text with code masked out, positions unchanged.</param>
	/// <param name="Text">The saved text, for line numbers.</param>
	/// <param name="ListCount">How many markers parsed as lists.</param>
	/// <returns>One plain-English message per problem.</returns>
	public static IEnumerable<string> FindProblems(string Prose, string Text, int ListCount)
	{
		foreach (Match Directive in DirectiveRegex().Matches(Prose))
		{
			int LineStart = Directive.Index == 0 ? 0 : Prose.LastIndexOf('\n', Directive.Index - 1) + 1;
			int LineEnd = Prose.IndexOf('\n', Directive.Index);
			string Line = Prose[LineStart..(LineEnd < 0 ? Prose.Length : LineEnd)];
			if (Line.StartsWith("    ", StringComparison.Ordinal) || Line.StartsWith('\t')) continue;
			string Trimmed = Line.Trim();
			int LineNumber = Text.AsSpan(0, Directive.Index).Count('\n') + 1;
			if (Directive.Groups["name"].Value == "CategoryArticles")
			{
				yield return $"Line {LineNumber}: {{{{CategoryArticles}}}} was renamed {Marker}, so it shows as text. "
					+ $"Write {Marker}, or {SkipLinkedMarker} to list only the members the page does not already link.";
			}
			else if (Trimmed is Marker or SkipLinkedMarker) continue;
			else if (Trimmed != Directive.Value)
			{
				yield return $"Line {LineNumber}: {Directive.Value} must be on a line of its own, so here it shows as text.";
			}
			else
			{
				yield return $"Line {LineNumber}: {Directive.Value} shows as text. The only option is SkipLinked: write "
					+ $"{Marker} for every member, or {SkipLinkedMarker} for the members the page does not already link.";
			}
		}
		if (ListCount > 1)
		{
			yield return $"This page has {ListCount} {{{{CategoryMembers}}}} lists, so members show more than once. Use one: "
				+ $"{Marker} for every member, or {SkipLinkedMarker} after the members you list by hand.";
		}
	}

	/// <summary>
	/// Finds problems that depend on where the text is saved: a list on a page that is not a category page, and a
	/// category page with members that lists none of them, so readers cannot reach them from it.
	/// </summary>
	/// <param name="Text">The saved text.</param>
	/// <param name="Type">The saved article's type.</param>
	/// <param name="UrlSlug">The saved article's slug.</param>
	/// <param name="Context">The request database context, for counting members.</param>
	/// <param name="Pipeline">The article pipeline.</param>
	/// <param name="SiteId">The site the article belongs to.</param>
	/// <param name="Culture">The article's language.</param>
	/// <param name="CancellationToken">Request cancellation.</param>
	/// <returns>A task whose result holds at most one message; empty when the placement is fine.</returns>
	public static async Task<IReadOnlyList<string>> FindPlacementProblemsAsync(string? Text, ArticleType Type, string? UrlSlug,
		WikiWikiWorldDbContext Context, MarkdownPipeline Pipeline, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(UrlSlug)) return [];
		bool HasList = !string.IsNullOrWhiteSpace(Text) && Markdown.Parse(Text, Pipeline).Descendants<CategoryMembersBlock>().Any();
		if (Type != ArticleType.Category)
		{
			return HasList
				? [$"{Marker} lists members only on a category page (type Category, slug {SlugPrefix}<name>); here it shows a note instead."]
				: [];
		}
		if (HasList) return [];
		int Count = await CountMembersAsync(Context, CategorySlugOf(UrlSlug), SiteId, Culture, CancellationToken);
		return Count == 0 ? [] :
		[
			$"This category has {Count} {(Count == 1 ? "member" : "members")}, but the page does not list them. Add {Marker} "
				+ $"where the list belongs, or {SkipLinkedMarker} to list only the members the page does not already link."
		];
	}

	/// <summary>A <c>{{CategoryMembers…}}</c> or old <c>{{CategoryArticles…}}</c> directive on one line.</summary>
	[GeneratedRegex(@"\{\{(?<name>CategoryMembers|CategoryArticles)\b[^\n{}]*\}\}")]
	private static partial Regex DirectiveRegex();
}

/// <summary>A member's plain-text title and routing metadata, without its body.</summary>
/// <param name="Id">Revision identifier used to break ordering ties.</param>
/// <param name="Title">Plain-text article title.</param>
/// <param name="Slug">Stored article slug.</param>
/// <param name="Type">Namespace used by canonical routing.</param>
public sealed record CategoryMemberLink(int Id, string Title, string Slug, ArticleType Type);

/// <summary>A standalone category member list marker and its request-specific results.</summary>
/// <param name="Parser">Parser creating this node.</param>
public sealed class CategoryMembersBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>Gets or sets whether the list leaves out members the page already links, and prints no heading.</summary>
	public bool SkipLinked { get; set; }
	/// <summary>Gets or sets the bounded list of current members.</summary>
	public IReadOnlyList<CategoryMemberLink> Items { get; set; } = [];
	/// <summary>Gets or sets the canonical category path; null indicates unsupported placement.</summary>
	public string? Path { get; set; }
	/// <summary>Gets or sets the clamped one-based page number.</summary>
	public int Page { get; set; }
	/// <summary>Gets or sets the number of available pages, with a minimum of one.</summary>
	public int PageCount { get; set; }
}

/// <summary>Recognizes only a complete standalone member list marker, preserving malformed input as text.</summary>
public sealed class CategoryMembersParser : BlockParser
{
	/// <summary>Registers the opening brace as the marker trigger.</summary>
	public CategoryMembersParser() => OpeningCharacters = ['{'];
	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		if (Processor.IsCodeIndent) return BlockState.None;
		string Line = Processor.Line.ToString().Trim();
		if (Line is not (CategoryMembersExtension.Marker or CategoryMembersExtension.SkipLinkedMarker)) return BlockState.None;
		Processor.NewBlocks.Push(new CategoryMembersBlock(this) { SkipLinked = Line == CategoryMembersExtension.SkipLinkedMarker });
		return BlockState.BreakDiscard;
	}
}

/// <summary>Writes escaped member links and ordinary server-side pagination without JavaScript.</summary>
public sealed class CategoryMembersRenderer : HtmlObjectRenderer<CategoryMembersBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, CategoryMembersBlock Block)
	{
		if (Block.Path is null)
		{
			Renderer.WriteLine($"<p>{WebUtility.HtmlEncode(SharedResource.Text("{{CategoryMembers}} is available on category articles."))}</p>");
			return;
		}
		// The SkipLinked list sits under the editor's own heading, such as "Everything else", and is simply absent when
		// the page already links every member.
		if (Block.SkipLinked && Block.Items.Count == 0) return;
		Renderer.WriteLine("<div class=\"category-articles\">");
		if (!Block.SkipLinked) Renderer.WriteLine($"<h2>{WebUtility.HtmlEncode(SharedResource.Text("Articles in this category"))}</h2>");
		if (Block.Items.Count == 0) Renderer.WriteLine($"<p>{WebUtility.HtmlEncode(SharedResource.Text("No articles are currently listed in this category."))}</p>");
		else
		{
			Renderer.WriteLine("<ul>");
			foreach (CategoryMemberLink Item in Block.Items)
			{
				Renderer.Write("<li><a href=\"");
				Renderer.WriteEscapeUrl(ArticleUrlHelper.BuildArticlePath(Item.Slug, Item.Type));
				Renderer.Write("\">");
				Renderer.WriteEscape(Item.Title);
				Renderer.WriteLine("</a></li>");
			}
			Renderer.WriteLine("</ul>");
		}
		if (Block.PageCount > 1)
		{
			Renderer.WriteLine($"<nav aria-label=\"{WebUtility.HtmlEncode(SharedResource.Text("Category articles"))}\">");
			if (Block.Page > 1) WritePageLink(Renderer, Block.Path, Block.Page - 1, SharedResource.Text("Previous"));
			Renderer.Write($" <span>{WebUtility.HtmlEncode(SharedResource.Format("Page {0} of {1}", Block.Page, Block.PageCount))}</span> ");
			if (Block.Page < Block.PageCount) WritePageLink(Renderer, Block.Path, Block.Page + 1, SharedResource.Text("Next"));
			Renderer.WriteLine("</nav>");
		}
		Renderer.WriteLine("</div>");
	}

	/// <summary>Writes a navigation link with a clean page-1 URL or lowercase query parameter for later pages.</summary>
	/// <param name="Renderer">HTML writer.</param>
	/// <param name="Path">Canonical category path.</param>
	/// <param name="Page">Destination page number.</param>
	/// <param name="Label">Visible navigation label.</param>
	private static void WritePageLink(HtmlRenderer Renderer, string Path, int Page, string Label)
	{
		Renderer.Write("<a href=\"");
		string Url = Page <= 1 ? Path : Path + "?categorypage=" + Page.ToString(CultureInfo.InvariantCulture);
		Renderer.WriteEscapeUrl(Url);
		Renderer.Write("\">");
		Renderer.WriteEscape(Label);
		Renderer.Write("</a>");
	}
}
