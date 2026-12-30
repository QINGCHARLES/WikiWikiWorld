using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Protects cover links against adding culture path segments on culture-specific hosts and verifies HTML escaping.
/// </summary>
public sealed class CoverGridTests
{
	/// <summary>Checks indexed references, variant covers, shared downloads and publication identity across editions.</summary>
	/// <returns>A task completing after the SQLite queries for dated and undated issues.</returns>
	[Fact]
	public async Task IssueWarningsDistinguishSharedCoversFromMatchingPublicationDates()
	{
		using SqliteConnection Connection = new("Data Source=:memory:");
		Connection.Open();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid EditorId = Guid.NewGuid();
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new InfoboxExtension())
			.Use(new CoverCarouselExtension()).Use(new CoverGridExtension()).Use(new DownloadsBoxExtension([])).Build();
		const string Issue = "{{Infobox PublicationIssue\nPublication=[Paper](/paper) |#|\nCoverDate=June 1997\n}}";
		const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
		const string File = "\n\n{{DownloadsBox " + Hash + "}}";
		const string Gallery = "\n\n{{CoverCarousel\nCoverImage=file:front\n|~|\nCoverImage=file:alternate\n}}";
		const string Other = "{{Infobox PublicationIssue\nPublication=[Other](/other) |#|\nCoverDate=June 1997\n}}\n\n[Paper](/paper)";
		ArticleRevision Current = new()
		{
			CanonicalArticleId = Guid.NewGuid(), SiteId = 1, Culture = "en", Title = "Paper - June 1997",
			UrlSlug = "paper-june", Type = ArticleType.Article, Text = Issue + Gallery + File, IsCurrent = true,
			RevisionReason = "Test issue", CreatedByUserId = EditorId, DateCreated = DateTimeOffset.UtcNow
		};
		ArticleRevision[] Articles =
		[
			Current,
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "other-cover", Text = Other + Gallery },
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "same-date", Text = Issue + "\n\n```" + File + "\n```" },
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "other-title", Text = Other + File },
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "other-language", Culture = "ja" },
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "other-site", SiteId = 2 },
			Current with { IsCurrent = false, UrlSlug = "earlier", DateCreated = Current.DateCreated.AddDays(-1) },
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "deleted", DateDeleted = Current.DateCreated },
			Current with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "different-month",
				Text = Issue.Replace("June", "July", StringComparison.Ordinal) + "\n\nSee June 1997." + File }
		];
		Context.ArticleRevisions.AddRange(Articles);
		await Context.SaveChangesAsync();
		Context.ChangeTracker.Clear();
		foreach (ArticleRevision Article in Articles)
		{
			foreach ((string Target, ArticleReferenceKind Kind) in ArticleReferenceExtractor.Extract(Article.Text, null, Pipeline))
			{
				Context.ArticleReferences.Add(new ArticleReference { ArticleRevisionId = Article.Id, TargetSlug = Target, Kind = Kind });
			}
		}
		await Context.SaveChangesAsync();
		IssuePublication Parent = new("Paper", null, null) { Text = "{{CoverGrid\npaper-june\n}}" };
		IReadOnlyList<string> Results = await ArticleSaveWarnings.FindGridProblemsAsync(Current.Text, Current.UrlSlug,
			Parent, Context, Pipeline, 1, "en", default);
		Assert.Collection(Results,
			x => Assert.Contains("/other-cover uses the same cover file", x, StringComparison.Ordinal),
			x => Assert.Contains("/different-month also links to this download", x, StringComparison.Ordinal),
			x => Assert.Contains("/same-date has the same publication", x, StringComparison.Ordinal));
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Issue, Current.UrlSlug, Parent, Context, Pipeline, 1, "en", default));
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(Issue.Replace("June ", "", StringComparison.Ordinal),
			Current.UrlSlug, Parent, Context, Pipeline, 1, "en", default));
		string Undated = Issue.Replace("June 1997", "Unknown", StringComparison.Ordinal) + Gallery.Replace("front", "new", StringComparison.Ordinal);
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Undated, Current.UrlSlug, Parent, Context, Pipeline, 1, "en", default));

		string NoDate = Issue.Replace("June 1997", "Unknown", StringComparison.Ordinal);
		string Different = File.Replace(Hash, new string('b', 64), StringComparison.Ordinal);
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(NoDate + Different, Current.UrlSlug, Parent, Context, Pipeline, 1, "en", default));
		string Shared = NoDate + Different + File.Replace(Hash, Hash.ToUpperInvariant(), StringComparison.Ordinal);
		string Notice = Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Shared, Current.UrlSlug, Parent, Context, Pipeline, 1, "en", default));
		Assert.Contains("/different-month also links to this download (SHA-256 starts with 0123456789ab)", Notice, StringComparison.Ordinal);

		const string Grid = "{{CoverGrid\npaper-june |#| CoverImage=file:alternate\nsame-date\ndifferent-month\n}}";
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(Grid, "paper", null, Context, Pipeline, 1, "en", default));
		string WrongIssue = Grid.Replace("same-date", "same-date |#| CoverImage=file:alternate", StringComparison.Ordinal);
		string Warning = Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(WrongIssue, "paper", null, Context, Pipeline, 1, "en", default));
		Assert.Contains("/same-date", Warning, StringComparison.Ordinal);
	}

	/// <summary>Checks both save directions, including stale images, alternate covers, unlinked tiles and former slugs.</summary>
	/// <returns>A task that completes after querying the SQLite reference index and rendering parser.</returns>
	[Fact]
	public async Task GridWarningsCompareCurrentIssuesWithParsedLinks()
	{
		using SqliteConnection Connection = new("Data Source=:memory:");
		Connection.Open();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid EditorId = Guid.NewGuid();
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		const string Text = "{{Eyebrow MAGAZINEISSUE}}\n{{Infobox PublicationIssue\nPublication=[*Paper*](/paper)\n}}";
		ArticleRevision Issue = new()
		{
			CanonicalArticleId = Guid.NewGuid(), SiteId = 1, Culture = "en", Title = "Paper - June",
			UrlSlug = "paper-june", Type = ArticleType.Article, Text = Text, IsCurrent = true,
			RevisionReason = "Test issue", CreatedByUserId = EditorId, DateCreated = DateTimeOffset.UtcNow
		};
		Context.ArticleRevisions.AddRange(Issue with { IsCurrent = false, UrlSlug = "old-june", DateCreated = Issue.DateCreated.AddDays(-1) }, Issue);
		await Context.SaveChangesAsync();
		Context.ArticleReferences.Add(new ArticleReference
		{
			ArticleRevisionId = Issue.Id, TargetSlug = "paper", Kind = ArticleReferenceKind.SourceLink
		});
		await Context.SaveChangesAsync();
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverGridExtension()).Use(new CoverCarouselExtension()).Build();
		const string Linked = "{{CoverGrid\nTitle=May\n}}\n\n{{CoverGrid\nGroup=Summer\nold-june |#| Title=June\n}}";
		const string Broken = "{{CoverGrid\nTitle=June\n|~|\nImage=file:cover |#| Link=paper-july\n}}";
		IssuePublication Parent = new("Paper", null, null) { Text = Linked };
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(Text, Issue.UrlSlug, Parent, Context, Pipeline, 1, "en", default));
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Text, Issue.UrlSlug, Parent with { Text = "" }, Context, Pipeline, 1, "en", default));
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(Linked, "paper", null, Context, Pipeline, 1, "en", default));
		IReadOnlyList<string> Warnings = await ArticleSaveWarnings.FindGridProblemsAsync(Broken, "paper", null, Context, Pipeline, 1, "en", default);
		Assert.Contains(Warnings, w => w.Contains("paper-june", StringComparison.Ordinal));
		Assert.Contains(Warnings, w => w.Contains("legacy", StringComparison.Ordinal));
		CoverGridBlock Imported = Markdown.Parse(Broken, Pipeline).Descendants<CoverGridBlock>().Single();
		Assert.Equal(["paper-july"], CoverGridExtension.LinkedTiles(Imported).Select(x => x.Article));
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync("Publication", "paper", null, Context, Pipeline, 1, "en", default));
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync("Publication", "paper", null, Context, Pipeline, 1, "ja", default));

		const string Pinned = "{{CoverGrid\nTitle=May |#| CoverImage=file:may\npaper-june |#| CoverImage=file:alternate\n}}";
		const string Gallery = "\n\n{{CoverCarousel\nCoverImage=file:front\n|~|\nCoverImage=file:alternate\n}}";
		IssuePublication WithOverride = Parent with { Text = Pinned };
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(Text + Gallery, Issue.UrlSlug, WithOverride, Context, Pipeline, 1, "en", default));
		string Removed = Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Text, Issue.UrlSlug, WithOverride, Context, Pipeline, 1, "en", default));
		Assert.Contains("file:alternate", Removed, StringComparison.Ordinal);
		Assert.Contains("/paper-june", Removed, StringComparison.Ordinal);
		Assert.Contains("CoverImage", Removed, StringComparison.Ordinal);
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Pinned, "paper", null, Context, Pipeline, 1, "en", default));
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync(Pinned, "paper", null, Context, Pipeline, 1, "ja", default));
		string Renamed = Pinned.Replace("paper-june", "old-june", StringComparison.Ordinal);
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Renamed, "paper", null, Context, Pipeline, 1, "en", default));
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync(Text, Issue.UrlSlug, Parent with { Text = Renamed }, Context, Pipeline, 1, "en", default));
	}

	/// <summary>Protects authored headings, duplicate group labels and escaped fragment link text.</summary>
	[Fact]
	public void GroupLinksTargetUniqueVisibleSections()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverGridExtension()).Build();
		MarkdownDocument Document = Markdown.Parse("{{CoverGrid\nfirst\nsecond\nthird\n}}", Pipeline);
		CoverGridBlock Grid = Document.OfType<CoverGridBlock>().Single();
		Grid.LinkedArticleCount = 3;
		Grid.Groups.AddRange([(null, 1), ("1990s & <special>", 1), ("1990s & <special>", 1)]);
		foreach (string Slug in new[] { "first", "second", "third" })
		{
			Grid.CachedCoverImages.Add((null, null, Slug, "/" + Slug));
		}
		HeadingAnchorExtension.ReserveId(Document, "issue-grid");
		Assert.Equal(("issue-grid-1", 3), CoverGridExtension.PrepareNavigation(Document));
		using IDocument Html = new HtmlParser().ParseDocument(Render(Document, Pipeline));
		IHtmlCollection<IElement> Links = Html.QuerySelectorAll("#issue-grid-1 nav a");
		Assert.Equal(2, Links.Length);
		Assert.NotEqual(Links[0].GetAttribute("href"), Links[1].GetAttribute("href"));
		Assert.All(Links, Link =>
		{
			Assert.Equal("1990s & <special>", Link.TextContent);
			IElement Target = Assert.Single(Html.QuerySelectorAll(Link.GetAttribute("href")!));
			Assert.Equal(Link.TextContent, Target.QuerySelector(".cover-grid-group-label")!.TextContent);
		});
		Assert.Equal(3, Html.QuerySelectorAll(".cover-grid a").Length);
	}

	/// <summary>Skips ambiguous pages instead of treating a partial grid as a publication total.</summary>
	[Fact]
	public void MultipleGridsHaveNoCombinedJump()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverGridExtension()).Build();
		MarkdownDocument Document = Markdown.Parse("{{CoverGrid\nfirst\n}}\n\n{{CoverGrid\nsecond\n}}", Pipeline);
		Assert.Equal(2, Document.OfType<CoverGridBlock>().Count());
		foreach (CoverGridBlock Block in Document.OfType<CoverGridBlock>())
		{
			Block.LinkedArticleCount = 1;
		}
		Assert.Null(CoverGridExtension.PrepareNavigation(Document));
	}

	/// <summary>Ensures that complete link paths and captions are emitted with HTML escaping.</summary>
	[Fact]
	public void CoverLinksUseRootRelativeArticlePaths()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new CoverGridExtension()).Build();
		MarkdownDocument Document = Markdown.Parse("{{CoverGrid\nfirst-issue\nsecond-issue\n}}", Pipeline);
		CoverGridBlock Block = Document.Descendants<CoverGridBlock>().Single();
		Block.CachedCoverImages.Add(("/first-cover.jpg", null, "First \"issue\" & <more>", "/first-issue"));
		Block.CachedCoverImages.Add(("/second-cover.jpg", null, "Second issue", "/second-issue"));

		string RenderedHtml = Render(Document, Pipeline);
		using IDocument Html = new HtmlParser().ParseDocument(RenderedHtml);
		string[] Links = [.. Html.QuerySelectorAll(".cover-grid a").Select(x => x.GetAttribute("href")!)];

		Assert.Equal(["/first-issue", "/second-issue"], Links);
		Assert.DoesNotContain("<style>", RenderedHtml);
		Assert.Equal("First \"issue\" & <more>", Html.QuerySelector(".cover-grid figure img")!.GetAttribute("alt"));
		Assert.Equal("First \"issue\" & <more>", Html.QuerySelector(".cover-grid figcaption")!.TextContent);
	}

	/// <summary>Verifies overrides, existing slug-only markup, direct file links, and placeholders through SQLite enrichment.</summary>
	/// <returns>A task that completes after checking the rendered grid.</returns>
	[Fact]
	public async Task MixedEntriesRenderCaptionsAndLinkOnlyToResolvedDestinations()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid EditorId = Guid.NewGuid();
		Guid FileId = Guid.NewGuid();
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		FileRevision CoverFile = new()
		{
			CanonicalFileId = FileId,
			IsCurrent = true,
			Type = FileType.Image2D,
			Filename = "cover.jpg",
			MimeType = "image/jpeg",
			FileSizeBytes = 100,
			ImageWidthPixels = 800,
			RevisionReason = "Test cover",
			SourceAndRevisionReasonCulture = "ja",
			CreatedByUserId = EditorId,
			DateCreated = Now
		};
		Context.FileRevisions.Add(CoverFile);
		ArticleRevision Issue = new()
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = 1,
			Culture = "ja",
			Title = "Original issue title",
			UrlSlug = "issue-with-article",
			Type = ArticleType.Article,
			Text = "{{CoverCarousel CoverImage=file:cover-file}}",
			IsCurrent = true,
			RevisionReason = "Test issue",
			CreatedByUserId = EditorId,
			DateCreated = Now
		};
		Context.ArticleRevisions.AddRange(Issue,
			Issue with
			{
				CanonicalArticleId = Guid.NewGuid(), CanonicalFileId = FileId, Type = ArticleType.File,
				Title = "Original file title", UrlSlug = "cover-file", Text = "Test file article"
			},
			Issue with
			{
				CanonicalArticleId = Guid.NewGuid(), Title = "Issue with no cover", UrlSlug = "coverless-issue",
				Text = "Test issue without a cover"
			});
		await Context.SaveChangesAsync();

		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverGridExtension()).Build();
		MarkdownDocument Document = Markdown.Parse("""
			{{CoverGrid
			issue-with-article
			issue-with-article |#| tItLe=April–May & <special>
			Title=June–July |#| CoverImage=file:cover-file
			Title=August–September
			coverless-issue
			future-issue |#| Title=Future issue
			}}
			""", Pipeline);
		await CoverGridExtension.EnrichAsync(Document, Context, 1, "ja");
		Assert.Equal(("issue-grid", 2), CoverGridExtension.PrepareNavigation(Document));

		using IDocument Html = new HtmlParser().ParseDocument(Render(Document, Pipeline));
		IHtmlCollection<IElement> Tiles = Html.QuerySelectorAll(".cover-grid > *");
		Assert.Equal(
			["Original issue title", "April–May & <special>", "June–July", "August–September", "Issue with no cover", "Future issue"],
			Tiles.Select(x => x.QuerySelector("figcaption")!.TextContent));
		Assert.Equal(["/issue-with-article", "/issue-with-article", "/file:cover-file", null, "/coverless-issue", null],
			Tiles.Select(x => x.GetAttribute("href")));
		Assert.All(Tiles.Take(3), Tile =>
			Assert.Equal($"/sitefiles/1/images/{FileId}/{CoverFile.Id}.jpg", Tile.QuerySelector("img")!.GetAttribute("src")));
		Assert.All(Tiles.Skip(3), Tile =>
		{
			Assert.NotNull(Tile.QuerySelector(".cover-grid-placeholder"));
			Assert.Null(Tile.QuerySelector("img"));
		});

		MarkdownDocument TitleOnly = Markdown.Parse("{{CoverGrid\nTitle=October–November\n}}", Pipeline);
		await CoverGridExtension.EnrichAsync(TitleOnly, Context, 1, "ja");
		Assert.Null(CoverGridExtension.PrepareNavigation(TitleOnly));
		using IDocument TitleOnlyHtml = new HtmlParser().ParseDocument(Render(TitleOnly, Pipeline));
		Assert.Equal("October–November", TitleOnlyHtml.QuerySelector(".cover-grid > figure figcaption")?.TextContent);
	}

	/// <summary>Runs the pipeline's HTML renderer on an enriched document.</summary>
	/// <param name="Document">The document to render.</param>
	/// <param name="Pipeline">The pipeline that registered the cover grid renderer.</param>
	/// <returns>The generated HTML fragment.</returns>
	private static string Render(MarkdownDocument Document, MarkdownPipeline Pipeline)
	{
		using StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Pipeline.Setup(Renderer);
		Renderer.Render(Document);
		return Writer.ToString();
	}
}
