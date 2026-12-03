namespace WikiWikiWorld.Web.Pages;

using Markdig;
using Markdig.Syntax;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Page model for the home page, displaying a grid of recent articles with covers or fallback header images.
/// </summary>
/// <param name="Context">The database context.</param>
/// <param name="SiteResolverService">The site resolver service.</param>
public sealed class IndexModel(
	WikiWikiWorldDbContext Context,
	SiteResolverService SiteResolverService) : BasePageModel(SiteResolverService)
{
	/// <summary>
	/// Parses the existing publication directives for grid labels without rendering or enriching the articles.
	/// </summary>
	private static readonly MarkdownPipeline PublicationPipeline = new MarkdownPipelineBuilder()
		.Use(new EyebrowExtension())
		.Use(new InfoboxExtension())
		.DisableHtml()
		.Build();

	/// <summary>
	/// Curated top-level magazine categories shown as pills on the home page, in display order.
	/// </summary>
	/// <remarks>
	/// Slugs are fixed rather than derived from titles, because titles such as "News &amp; Politics",
	/// "Women's Interest" and "LGBTQ+" do not slugify cleanly. Titles are translation keys: the home page shows
	/// them in the request's UI language, while slugs stay the same on every culture.
	/// </remarks>
	// l10n: "News & Politics", "General Interest", "Ideas & Criticism", "Business & Finance", "Law & Justice", "Science & Nature", "Computing", "Technology", "Video Games", "Games & Puzzles", "History", "Military & Defence", "Art & Design", "Photography", "Architecture", "Music", "Film, TV & Radio", "Performing Arts", "Celebrity & Royalty", "Literature & Fiction", "Comics & Manga", "Humour & Satire", "True Crime", "Women's Interest", "Men's Interest", "LGBTQ+", "Fashion & Beauty", "Home & Garden", "Food & Drink", "Travel & Outdoors", "Health & Medicine", "Sport & Fitness", "Hunting, Shooting & Angling", "Transport & Vehicles", "Hobbies & Crafts", "Collecting & Antiques", "Pets & Animals", "Farming & Rural Life", "Children & Youth", "Family & Relationships", "Education & Careers", "Religion & Belief", "Paranormal & Esoteric", "Consumer & Shopping", "Trade & Professional", "Adult"
	public static IReadOnlyList<HomeCategory> Categories { get; } =
	[
		new("News & Politics", "news-politics"),
		new("General Interest", "general-interest"),
		new("Ideas & Criticism", "ideas-criticism"),
		new("Business & Finance", "business-finance"),
		new("Law & Justice", "law-justice"),
		new("Science & Nature", "science-nature"),
		new("Computing", "computing"),
		new("Technology", "technology"),
		new("Video Games", "video-games"),
		new("Games & Puzzles", "games-puzzles"),
		new("History", "history"),
		new("Military & Defence", "military-defence"),
		new("Art & Design", "art-design"),
		new("Photography", "photography"),
		new("Architecture", "architecture"),
		new("Music", "music"),
		new("Film, TV & Radio", "film-tv-radio"),
		new("Performing Arts", "performing-arts"),
		new("Celebrity & Royalty", "celebrity-royalty"),
		new("Literature & Fiction", "literature-fiction"),
		new("Comics & Manga", "comics-manga"),
		new("Humour & Satire", "humour-satire"),
		new("True Crime", "true-crime"),
		new("Women's Interest", "womens-interest"),
		new("Men's Interest", "mens-interest"),
		new("LGBTQ+", "lgbtq"),
		new("Fashion & Beauty", "fashion-beauty"),
		new("Home & Garden", "home-garden"),
		new("Food & Drink", "food-drink"),
		new("Travel & Outdoors", "travel-outdoors"),
		new("Health & Medicine", "health-medicine"),
		new("Sport & Fitness", "sport-fitness"),
		new("Hunting, Shooting & Angling", "hunting-shooting-angling"),
		new("Transport & Vehicles", "transport-vehicles"),
		new("Hobbies & Crafts", "hobbies-crafts"),
		new("Collecting & Antiques", "collecting-antiques"),
		new("Pets & Animals", "pets-animals"),
		new("Farming & Rural Life", "farming-rural-life"),
		new("Children & Youth", "children-youth"),
		new("Family & Relationships", "family-relationships"),
		new("Education & Careers", "education-careers"),
		new("Religion & Belief", "religion-belief"),
		new("Paranormal & Esoteric", "paranormal-esoteric"),
		new("Consumer & Shopping", "consumer-shopping"),
		new("Trade & Professional", "trade-professional"),
		new("Adult", "adult"),
	];

	/// <summary>
	/// Gets the list of articles with their resolved cover or header image information to display.
	/// </summary>
	public List<ArticleWithCover> ArticlesWithCovers { get; private set; } = [];

	/// <summary>
	/// The number of candidate articles loaded per batch, both on the first page and for each "Show more".
	/// </summary>
	public const int BatchSize = 100;

	/// <summary>
	/// Gets the query string ("before=…&amp;beforeid=…", led by "category=…&amp;" when filtered) that loads the next batch, or <see langword="null"/>
	/// when no older candidates remain.
	/// </summary>
	/// <remarks>
	/// The cursor is the last candidate of this batch (its revision timestamp and ID), not an offset: an
	/// article created or edited after this page loaded moves to the top, and an offset would then repeat
	/// cards already shown. A candidate whose artwork cannot be resolved is skipped, so a batch can show
	/// fewer than <see cref="BatchSize"/> cards.
	/// </remarks>
	public string? NextPageQuery { get; private set; }

	/// <summary>
	/// Gets the category the grid is filtered to (slug without the <c>category:</c> prefix, from query <c>category</c>),
	/// or <see langword="null"/> when the grid shows every article.
	/// </summary>
	/// <remarks>
	/// The home pills link to <c>/?category={slug}</c>, so filtering works as an ordinary page load without JavaScript;
	/// <c>home-grid.js</c> swaps the grid in place instead. Any category slug is accepted, not only the pills'.
	/// </remarks>
	public string? SelectedCategory { get; private set; }

	/// <summary>
	/// Builds the home page address that shows the grid filtered to a category, or every article.
	/// </summary>
	/// <param name="CategorySlug">The category slug, or <see langword="null"/> for the unfiltered home page.</param>
	/// <returns>A root-relative URL such as <c>/?category=fashion-beauty</c>, or <c>/</c>.</returns>
	public static string FilterUrl(string? CategorySlug) =>
		CategorySlug is null ? "/" : $"/?category={Uri.EscapeDataString(CategorySlug)}";

	/// <summary>
	/// Gets the structured data describing Magazedia and this language edition, for the newest batch of Magazedia's home
	/// page; <see langword="null"/> on other sites and on later batches.
	/// </summary>
	public string? HomeJsonLd { get; private set; }

	/// <summary>
	/// Handles the GET request for the home page or, for a Datastar "Show more" request, the next batch of
	/// grid cards. The fragment carries Datastar headers that replace the old "Show more" button with the new
	/// cards and, while older candidates remain, a new button.
	/// </summary>
	/// <param name="Before">The timestamp of the last card already shown (query <c>before</c>), or <see langword="null"/> for the newest batch.</param>
	/// <param name="BeforeId">The revision ID of the last card already shown (query <c>beforeid</c>).</param>
	/// <param name="Offset">A legacy offset from older no-script links; negative values are treated as 0.</param>
	/// <param name="Category">The category slug to filter the grid to (query <c>category</c>), or <see langword="null"/>.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The full page, or the <c>_HomeCoverItems</c> fragment for Datastar requests.</returns>
	public async Task<IActionResult> OnGetAsync(DateTimeOffset? Before, int BeforeId, int Offset, string? Category, CancellationToken CancellationToken)
	{
		Offset = Math.Max(0, Offset);
		if (Before is not null && BeforeId <= 0)
		{
			Before = null;
		}
		SelectedCategory = string.IsNullOrWhiteSpace(Category) ? null : Category.Trim();
		await LoadBatchAsync(Before, BeforeId, Offset, CancellationToken);

		Response.Headers.Vary = "Datastar-Request";
		if (Request.Headers["Datastar-Request"] == "true")
		{
			Response.Headers["datastar-selector"] = "#home-more";
			Response.Headers["datastar-mode"] = "replace";
			return Partial("_HomeCoverItems", this);
		}

		// The no-script fallback pages through ?before=; only the newest, unfiltered batch is the indexable home page.
		// A filtered grid repeats what the category's own page lists.
		if (Before is not null || Offset > 0 || SelectedCategory is not null)
		{
			AllowSearchEngineIndexingOfPage = false;
		}
		else if (SiteResolverService.GetSite(SiteId) is { } Site)
		{
			SharePreview Preview = SharePreview.ForHome(Site, Request);
			MetaDescription = Preview.Description;
			SetShareCard(Preview);
			if (SiteId == MagazediaIdentity.SiteId)
			{
				HomeJsonLd = MagazediaIdentity.BuildHomeJsonLd(Preview.CanonicalUrl, Culture, Site.SiteName, Preview.Description);
			}
		}

		return Page();
	}

	/// <summary>
	/// Populates <see cref="ArticlesWithCovers"/> and <see cref="NextPageQuery"/> with one batch of the article
	/// grid, preferring each article's cover image and falling back to its first resolved header image.
	/// Resolves display titles for both publications and issues.
	/// </summary>
	/// <param name="Before">The timestamp of the last card already shown, or <see langword="null"/> for the newest batch.</param>
	/// <param name="BeforeId">The revision ID of the last card already shown.</param>
	/// <param name="Offset">A legacy offset applied after the cursor.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>A task that completes after the grid artwork and titles are resolved.</returns>
	private async Task LoadBatchAsync(DateTimeOffset? Before, int BeforeId, int Offset, CancellationToken CancellationToken)
	{
		// One extra candidate reveals whether another batch exists without a separate count query.
		LatestArticlesWithCoverOrHeaderSpec LatestSpec = new(SiteId, Culture, Before, BeforeId, Offset, BatchSize + 1, SelectedCategory);
		var Articles = await Context.ArticleRevisions
			.WithSpecification(LatestSpec)
			.Select(x => new { x.Id, x.Title, x.DisplayTitle, x.UrlSlug, x.Text, x.DateCreated })
			.ToListAsync(CancellationToken);

		if (Articles.Count > BatchSize)
		{
			Articles.RemoveAt(BatchSize);
			var Last = Articles[^1];
			string Timestamp = Last.DateCreated.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
			NextPageQuery = string.Create(CultureInfo.InvariantCulture,
				$"before={Uri.EscapeDataString(Timestamp)}&beforeid={Last.Id}");
			if (SelectedCategory is not null)
			{
				NextPageQuery = $"category={Uri.EscapeDataString(SelectedCategory)}&{NextPageQuery}";
			}
		}

		if (Articles.Count == 0)
		{
			return;
		}

		List<(string Title, string? DisplayTitle, string UrlSlug, DateTimeOffset DateCreated,
			HomeCoverKind Kind, string? CoverSlug, IReadOnlyList<HeaderImageReference> Headers)> Candidates = [with(capacity: Articles.Count)];
		HashSet<string> ImageSlugs = [with(StringComparer.OrdinalIgnoreCase)];

		foreach (var Article in Articles)
		{
			string? RawCoverSlug = ArticleCoverReference.Extract(Article.Text);
			string? NormalizedCoverSlug = !string.IsNullOrEmpty(RawCoverSlug)
				? SlugHelper.GenerateSlug(RawCoverSlug)
				: null;
			if (!string.IsNullOrEmpty(NormalizedCoverSlug))
			{
				ImageSlugs.Add(NormalizedCoverSlug);
			}

			IReadOnlyList<HeaderImageReference> Headers = ArticleCoverReference.ExtractHeaders(Article.Text);
			foreach (HeaderImageReference Header in Headers)
			{
				string NormalizedHeaderSlug = SlugHelper.GenerateSlug(Header.Slug);
				if (!string.IsNullOrEmpty(NormalizedHeaderSlug))
				{
					ImageSlugs.Add(NormalizedHeaderSlug);
				}
			}

			HomeCoverKind Kind = GetCoverKind(Article.Text, SiteId == 1 && !string.IsNullOrEmpty(NormalizedCoverSlug));
			Candidates.Add((Article.Title, Article.DisplayTitle, Article.UrlSlug, Article.DateCreated, Kind, NormalizedCoverSlug, Headers));
		}

		if (ImageSlugs.Count == 0)
		{
			return;
		}

		var ImageArticles = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && ImageSlugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null && x.CanonicalFileId.HasValue)
			.Select(x => new { x.UrlSlug, CanonicalFileId = x.CanonicalFileId!.Value })
			.ToListAsync(CancellationToken);

		List<Guid> FileIds = [.. ImageArticles
			.Select(c => c.CanonicalFileId)
			.Distinct()];

		if (FileIds.Count == 0)
		{
			return;
		}

		var Files = await Context.FileRevisions
			.AsNoTracking()
			.Where(f => FileIds.Contains(f.CanonicalFileId) && f.IsCurrent == true && f.DateDeleted == null)
			.Select(f => new { f.CanonicalFileId, f.Id, f.Filename, f.ImageWidthPixels })
			.ToListAsync(CancellationToken);

		Dictionary<string, Guid> ImageArticleLookup = ImageArticles.ToDictionary(
			a => a.UrlSlug,
			a => a.CanonicalFileId,
			StringComparer.OrdinalIgnoreCase);
		Dictionary<Guid, (int Id, string Filename, int? WidthPixels)> FileLookup = Files.ToDictionary(
			f => f.CanonicalFileId,
			f => (f.Id, f.Filename, f.ImageWidthPixels));

		Dictionary<string, DisplayTitleHelper.ResolvedLogoFile> Logos = await DisplayTitleHelper.LoadLogosAsync(
			Candidates.Select(c => c.DisplayTitle), Context, SiteId, Culture, CancellationToken);
		foreach (var Candidate in Candidates)
		{
			string TitleHtml = DisplayTitleHelper.RenderHtml(Candidate.DisplayTitle, Candidate.Title, Logos);
			string? TitleFitStyle = DisplayTitleHelper.BuildFitStyle(Candidate.DisplayTitle, Candidate.Title);
			if (TryResolveImageUrl(SiteId, Candidate.CoverSlug, ImageArticleLookup, FileLookup, out string? CoverUrl, out string? CoverSrcSet))
			{
				ArticlesWithCovers.Add(new ArticleWithCover(
					Candidate.Title,
					Candidate.UrlSlug,
					CoverUrl,
					Candidate.DateCreated,
					Candidate.Kind,
					TitleHtml,
					TitleFitStyle,
					SrcSet: CoverSrcSet));
				continue;
			}

			foreach (HeaderImageReference Header in Candidate.Headers)
			{
				string NormalizedHeaderSlug = SlugHelper.GenerateSlug(Header.Slug);
				if (TryResolveImageUrl(SiteId, NormalizedHeaderSlug, ImageArticleLookup, FileLookup, out string? HeaderUrl, out string? HeaderSrcSet))
				{
					ArticlesWithCovers.Add(new ArticleWithCover(
						Candidate.Title,
						Candidate.UrlSlug,
						HeaderUrl,
						Candidate.DateCreated,
						Candidate.Kind,
						TitleHtml,
						TitleFitStyle,
						IsHeaderImage: true,
						ImageFocus: Header.Focus,
						SrcSet: HeaderSrcSet));
					break;
				}
			}
		}
	}

	/// <summary>
	/// Classifies a grid entry using its eyebrow, then its publication infobox. A cover reference can
	/// identify a legacy Magazedia issue even if its cover file is missing and the grid uses its header.
	/// </summary>
	/// <param name="Text">The article Markdown.</param>
	/// <param name="HasLegacyIssueCover">Whether the Magazedia article references a cover.</param>
	/// <returns>The grid entry's publication kind, or <see cref="HomeCoverKind.Article"/> for other subjects.</returns>
	private static HomeCoverKind GetCoverKind(string Text, bool HasLegacyIssueCover)
	{
		MarkdownDocument Document = Markdown.Parse(Text, PublicationPipeline);
		EyebrowBlock? Eyebrow = Document.Descendants<EyebrowBlock>().FirstOrDefault(x => !x.IsMalformed);
		if (Eyebrow is not null)
		{
			return Eyebrow.Type switch
			{
				EyebrowType.Magazine or EyebrowType.Zine or EyebrowType.Journal or EyebrowType.Newsletter => HomeCoverKind.Publication,
				EyebrowType Type when EyebrowExtension.IsPublicationIssue(Type) => HomeCoverKind.Issue,
				_ => HomeCoverKind.Article
			};
		}

		foreach (InfoboxBlock Box in Document.OfType<InfoboxBlock>().Where(x => x.ClosingPosition >= 0))
		{
			if (string.Equals(Box.TypeName, InfoboxBlockParser.LegacyTypeName, StringComparison.OrdinalIgnoreCase)) return HomeCoverKind.Issue;
			if (string.Equals(Box.TypeName, "Publication", StringComparison.OrdinalIgnoreCase)) return HomeCoverKind.Publication;
		}

		return HasLegacyIssueCover ? HomeCoverKind.Issue : HomeCoverKind.Article;
	}

	/// <summary>
	/// Resolves a normalized file-article slug to its public sitefiles URL when both the file article and its current file revision exist.
	/// </summary>
	/// <param name="SiteId">The current site identifier.</param>
	/// <param name="NormalizedSlug">The normalized file-article slug, or <see langword="null"/>.</param>
	/// <param name="ImageArticleLookup">Lookup from file-article slug to canonical file ID.</param>
	/// <param name="FileLookup">Lookup from canonical file ID to current file revision ID, filename and recorded width.</param>
	/// <param name="ImageUrl">Receives the resolved image URL when found.</param>
	/// <param name="SrcSet">Receives the image's <c>srcset</c> of display sizes, or <see langword="null"/> when it has none.</param>
	/// <returns><see langword="true"/> when the image resolved; otherwise <see langword="false"/>.</returns>
	private static bool TryResolveImageUrl(
		int SiteId,
		string? NormalizedSlug,
		Dictionary<string, Guid> ImageArticleLookup,
		Dictionary<Guid, (int Id, string Filename, int? WidthPixels)> FileLookup,
		[System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? ImageUrl,
		out string? SrcSet)
	{
		if (!string.IsNullOrEmpty(NormalizedSlug) &&
			ImageArticleLookup.TryGetValue(NormalizedSlug, out Guid CanonicalFileId) &&
			FileLookup.TryGetValue(CanonicalFileId, out (int Id, string Filename, int? WidthPixels) File))
		{
			ImageUrl = ImageUrlHelper.BuildImageUrl(SiteId, CanonicalFileId, File.Id, File.Filename);
			SrcSet = ImageUrlHelper.BuildSrcSet(SiteId, CanonicalFileId, File.Id, File.Filename, File.WidthPixels);
			return true;
		}

		ImageUrl = null;
		SrcSet = null;
		return false;
	}
}

/// <summary>
/// Represents an article summary with its resolved cover or fallback header image for display on the index page.
/// </summary>
/// <param name="Title">The title of the article.</param>
/// <param name="UrlSlug">The URL slug of the article.</param>
/// <param name="ImageUrl">The URL of the cover or header image.</param>
/// <param name="DateCreated">The creation date of the current article revision.</param>
/// <param name="Kind">The subject classification used to select the title's visibility.</param>
/// <param name="TitleHtml">The safely rendered title overlay, including any logo configured for the article.</param>
/// <param name="TitleFitStyle">The article heading's width estimates for fitting title text to the card, when applicable.</param>
/// <param name="IsHeaderImage"><see langword="true"/> when <paramref name="ImageUrl"/> came from a fallback <c>{{HeaderImage}}</c> rather than a cover.</param>
/// <param name="ImageFocus">Optional vertical focus (<c>"top"</c>, <c>"center"</c>, or <c>"bottom"</c>) for header images.</param>
/// <param name="SrcSet">The image's <c>srcset</c> of smaller display sizes plus the original, or <see langword="null"/> when it has none.</param>
public sealed record ArticleWithCover(
	string Title,
	string UrlSlug,
	string ImageUrl,
	DateTimeOffset DateCreated,
	HomeCoverKind Kind,
	string TitleHtml,
	string? TitleFitStyle,
	bool IsHeaderImage = false,
	string? ImageFocus = null,
	string? SrcSet = null);

/// <summary>Distinguishes publication brands and issues from other articles in the homepage grid.</summary>
public enum HomeCoverKind
{
	/// <summary>An article about another subject.</summary>
	Article,

	/// <summary>A periodical or magazine brand.</summary>
	Publication,

	/// <summary>An individual issue of a periodical.</summary>
	Issue
}

/// <summary>
/// A home-page category pill, which filters the home grid to the category's members (<c>/?category={Slug}</c>).
/// </summary>
/// <param name="Title">The display label.</param>
/// <param name="Slug">The fixed URL slug, without the <c>category:</c> prefix.</param>
public sealed record HomeCategory(string Title, string Slug);
