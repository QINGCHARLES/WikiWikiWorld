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
	/// <summary>Checks both save directions, including a removed grid, an unlinked tile and a former slug.</summary>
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
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverGridExtension()).Build();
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
		Assert.Equal(["paper-july"], CoverGridExtension.ReferencedArticleSlugs(Imported));
		Assert.Single(await ArticleSaveWarnings.FindGridProblemsAsync("Publication", "paper", null, Context, Pipeline, 1, "en", default));
		Assert.Empty(await ArticleSaveWarnings.FindGridProblemsAsync("Publication", "paper", null, Context, Pipeline, 1, "ja", default));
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
