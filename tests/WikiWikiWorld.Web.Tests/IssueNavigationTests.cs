using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.MarkdigExtensions;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Verifies issue navigation through the article pipeline and its SQLite lookups.</summary>
public sealed class IssueNavigationTests
{
	/// <summary>Renders a rename boundary between the External links list and Citations, including a wide primary cover and a title-only legacy stub.</summary>
	/// <param name="BlankLineAfterList">Whether the article leaves an empty line between the list and navigation.</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task ShowsCanonicalTitlesAndCurrentDestinationsBeforeCitations(bool BlankLineAfterList)
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid EditorId = Guid.NewGuid();
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });

		Guid CoverId = Guid.NewGuid();
		FileRevision CoverFile = new()
		{
			CanonicalFileId = CoverId, IsCurrent = true, Type = FileType.Image2D, Filename = "wide-cover.jpg",
			MimeType = "image/jpeg", FileSizeBytes = 100, ImageWidthPixels = 1200, ImageHeightPixels = 900,
			RevisionReason = "Test cover", SourceAndRevisionReasonCulture = "en", CreatedByUserId = EditorId, DateCreated = DateTimeOffset.UtcNow
		};
		Context.FileRevisions.Add(CoverFile);
		ArticleRevision First = CreateIssue(EditorId, "form-and-field-issue-21") with
		{
			Title = "Form & Field <Special> - № 21 - April 1985",
			DisplayTitle = "№ 21",
			Text = """
				{{Eyebrow MAGAZINEISSUE}}

				```
				{{CoverCarousel CoverImage=file:example}}
				```

				{{CoverCarousel CoverImage=file:wide-cover |~| CoverImage=file:back-cover}}
				"""
		};
		ArticleRevision Last = CreateIssue(EditorId, "field-notes-issue-23") with
		{
			Title = "Field Notes - № 23 - August 1985", Text = "{{PublicationIssueInfobox CoverDate=1985-08}}"
		};
		Context.ArticleRevisions.AddRange(First,
			First with { UrlSlug = "form-issue-21", IsCurrent = false, DateCreated = First.DateCreated.AddDays(-1) },
			Last,
			CreateIssue(EditorId, "wide-cover") with { Type = ArticleType.File, CanonicalFileId = CoverId, Text = "Cover file" });
		await Context.SaveChangesAsync();

		ArticleRevision Middle = CreateIssue(EditorId, "field-notes-issue-22") with
		{
			Text = $$$"""
				{{Eyebrow MAGAZINEISSUE}}

				An issue with a source{{Citation title=A source}}.

				## External links

				- [Official issue page](https://example.com/issue)
				{{{(BlankLineAfterList ? "\n" : "")}}}{{IssueNavigation Previous=form-issue-21 |#| Next=field-notes-issue-23}}

				{{Citations}}
				"""
		};
		ArticleRenderer Renderer = CreateRenderer(Context);
		string Rendered = (await Renderer.RenderAsync(Middle, 1, "en", "/edit", CancellationToken.None)).Html;
		using IDocument Html = new HtmlParser().ParseDocument(Rendered);
		IElement Navigation = Assert.Single(Html.QuerySelectorAll("nav.issue-navigation"));
		Assert.Equal("Continue in this series", Navigation.QuerySelector("h2")?.TextContent);
		Assert.Equal("https://example.com/issue", Navigation.PreviousElementSibling?.QuerySelector("li a")?.GetAttribute("href"));
		Assert.True(Navigation.NextElementSibling?.ClassList.Contains("citations"));
		Assert.DoesNotContain("{{IssueNavigation", Rendered);
		IElement[] Links = [.. Navigation.QuerySelectorAll("a")];
		Assert.Equal(["prev", "next"], Links.Select(Link => Link.GetAttribute("rel")));
		Assert.Equal(["/form-and-field-issue-21", "/field-notes-issue-23"], Links.Select(Link => Link.GetAttribute("href")));
		Assert.Equal([First.Title, Last.Title], Links.Select(Link => Link.QuerySelector(".issue-title")?.TextContent));
		IElement Cover = Assert.Single(Navigation.QuerySelectorAll("img"));
		Assert.Equal($"/sitefiles/1/images/{CoverId}/{CoverFile.Id}.jpg", Cover.GetAttribute("src"));
		Assert.Contains(".w640.avif 640w", Cover.GetAttribute("srcset"));
		Assert.Equal("1200", Cover.GetAttribute("width"));
		Assert.Equal("900", Cover.GetAttribute("height"));
		Assert.Equal("", Cover.GetAttribute("alt"));
		Assert.DoesNotContain("<Special>", Rendered, StringComparison.OrdinalIgnoreCase);
		Assert.Empty(await FindWarningsAsync(Middle, Context));

		// A fresh article can claim a former slug. Use its live title and preserve a one-sided link.
		Context.ArticleRevisions.Add(CreateIssue(EditorId, "form-issue-21"));
		await Context.SaveChangesAsync();
		using IDocument Reused = new HtmlParser().ParseDocument((await Renderer.RenderAsync(Middle with
		{
			Text = "{{Eyebrow MAGAZINEISSUE}}\n\n{{IssueNavigation Previous=form-issue-21}}"
		}, 1, "en", "/edit", CancellationToken.None)).Html);
		IElement Remaining = Assert.Single(Reused.QuerySelectorAll(".issue-navigation a"));
		Assert.Equal("/form-issue-21", Remaining.GetAttribute("href"));
		Assert.Equal("form-issue-21", Remaining.QuerySelector(".issue-title")?.TextContent);
		Assert.Null(Remaining.QuerySelector("img"));
	}

	/// <summary>Skips unusable targets by canonical identity, status, namespace and article edition.</summary>
	[Fact]
	public async Task DropsInvalidTargetsAndShowsOnlyOneCardForAliases()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid EditorId = Guid.NewGuid();
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		ArticleRevision Source = CreateIssue(EditorId, "source");
		ArticleRevision Target = CreateIssue(EditorId, "次の号");
		Context.ArticleRevisions.AddRange(Source, Target,
			Source with { UrlSlug = "old-source", IsCurrent = false },
			Target with { UrlSlug = "old-target", IsCurrent = false },
			CreateIssue(EditorId, "deleted") with { DateDeleted = DateTimeOffset.UtcNow },
			CreateIssue(EditorId, "other-site") with { SiteId = 2 },
			CreateIssue(EditorId, "other-language") with { Culture = "ja" },
			CreateIssue(EditorId, "info") with { Type = ArticleType.Info },
			CreateIssue(EditorId, "publication") with { Text = "{{Eyebrow MAGAZINE}}" },
			CreateIssue(EditorId, "example") with { Text = "```\n{{Eyebrow MAGAZINEISSUE}}\n```" });
		await Context.SaveChangesAsync();
		ArticleRenderer Renderer = CreateRenderer(Context);

		foreach (string Previous in new[] { "source", "old-source", "deleted", "other-site", "other-language", "info", "publication", "example", "missing", "//external.example" })
		{
			ArticleRevision WithDirective = Source with
			{
				Text = $"{{{{Eyebrow MAGAZINEISSUE}}}}\n\n{{{{IssueNavigation Previous={Previous} |#| Next=次の号}}}}"
			};
			using IDocument Html = new HtmlParser().ParseDocument((await Renderer.RenderAsync(WithDirective, 1, "en", "/edit", CancellationToken.None)).Html);
			IElement Link = Assert.Single(Html.QuerySelectorAll(".issue-navigation a"));
			Assert.Equal("next", Link.GetAttribute("rel"));
			Assert.Equal(Target.Title, Link.QuerySelector(".issue-title")?.TextContent);
			Assert.Equal("/次の号", Uri.UnescapeDataString(Link.GetAttribute("href")!));
		}

		ArticleRevision Duplicate = Source with
		{
			Text = "{{Eyebrow MAGAZINEISSUE}}\n\n{{IssueNavigation Previous=old-target |#| Next=次の号}}\n\n{{IssueNavigation Next=次の号}}"
		};
		using IDocument Deduplicated = new HtmlParser().ParseDocument((await Renderer.RenderAsync(Duplicate, 1, "en", "/edit", CancellationToken.None)).Html);
		Assert.Equal("prev", Assert.Single(Deduplicated.QuerySelectorAll(".issue-navigation a")).GetAttribute("rel"));

		ArticleRevision Unresolved = Source with { Text = "{{Eyebrow MAGAZINEISSUE}}\n\n{{IssueNavigation Previous=deleted |#| Next=missing}}" };
		Assert.DoesNotContain("<nav", (await Renderer.RenderAsync(Unresolved, 1, "en", "/edit", CancellationToken.None)).Html);
		Assert.Equal(2, (await FindWarningsAsync(Unresolved, Context)).Count(Problem => Problem.Contains("active article", StringComparison.Ordinal)));
		Assert.Contains(await FindWarningsAsync(Duplicate, Context), Problem => Problem.Contains("same issue", StringComparison.Ordinal));
		Assert.Contains(await FindWarningsAsync(Duplicate, Context), Problem => Problem.Contains("only one", StringComparison.Ordinal));

		ArticleRevision Invalid = Source with
		{
			Text = "{{Eyebrow MAGAZINEISSUE}}\n\n{{IssueNavigation Previous=old-source |#| Next=publication}}"
		};
		IReadOnlyList<string> Warnings = await FindWarningsAsync(Invalid, Context);
		Assert.Contains(Warnings, Problem => Problem.Contains("links back to this issue", StringComparison.Ordinal));
		Assert.Contains(Warnings, Problem => Problem.Contains("not a usable issue", StringComparison.Ordinal));
	}

	/// <summary>Save warnings show actionable syntax and placement details and ignore code examples.</summary>
	[Fact]
	public async Task WarnsAboutMalformedOrMisplacedDirectives()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:");
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		ArticleRevision Issue = CreateIssue(Guid.NewGuid(), "source") with
		{
			Text = """
				{{Eyebrow MAGAZINEISSUE}}

				```
				{{IssueNavigation Next=code}}
				```

				Use `{{IssueNavigation Next=inline-code}}` here.

				{{Citations}}

				## More issues

				{{IssueNavigation Previous=/path |#| previous=repeat |#| Following=another}}

				An inline {{IssueNavigation Next=issue}} example.
				"""
		};
		IReadOnlyList<string> Warnings = await FindWarningsAsync(Issue, Context);
		Assert.Contains(Warnings, Problem => Problem.Contains("bare issue article slug", StringComparison.Ordinal));
		Assert.Contains(Warnings, Problem => Problem.Contains("only once", StringComparison.Ordinal));
		Assert.Contains(Warnings, Problem => Problem.Contains("property names", StringComparison.Ordinal));
		Assert.Contains(Warnings, Problem => Problem.Contains("immediately before", StringComparison.Ordinal));
		Assert.Contains(Warnings, Problem => Problem.Contains("own heading", StringComparison.Ordinal));
		Assert.Equal("Line 15: {{IssueNavigation}} needs its own line outside lists and quotes, closed with }}.",
			Assert.Single(Warnings, Problem => Problem.Contains("own line", StringComparison.Ordinal)));
		Assert.Contains(await FindWarningsAsync(Issue with
		{
			Type = ArticleType.File,
			Text = "{{Eyebrow MAGAZINEISSUE}}\n\n{{IssueNavigation Next=another}}"
		}, Context), Problem => Problem.Contains("issue articles only", StringComparison.Ordinal));
	}

	/// <summary>Leaves Markdown examples literal and skips navigation lookups when the directive cannot apply.</summary>
	[Theory]
	[InlineData("Ordinary body text.")]
	[InlineData("Inline {{IssueNavigation Previous=issue}} example.")]
	[InlineData("```\n{{IssueNavigation Previous=issue}}\n```")]
	[InlineData("> {{IssueNavigation Previous=issue}}")]
	[InlineData("- {{IssueNavigation Previous=issue}}")]
	[InlineData("- List item\n  {{IssueNavigation Previous=issue}}")]
	[InlineData("> - Quoted list item\n> {{IssueNavigation Previous=issue}}")]
	[InlineData("    {{IssueNavigation Previous=issue}}")]
	[InlineData("{{IssueNavigation Previous=issue}} trailing text")]
	[InlineData("{{IssueNavigation Previous=issue")]
	[InlineData("{{IssueNavigation Previous=issue |#| Previous=another}}")]
	public async Task NonNavigatingSourceNeedsNoDatabaseTables(string Text)
	{
		await using SqliteConnection Connection = new("Data Source=:memory:");
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		ArticleRevision Issue = CreateIssue(Guid.NewGuid(), "source") with { Text = "{{Eyebrow MAGAZINEISSUE}}\n\n" + Text };
		ArticleRenderer Renderer = CreateRenderer(Context);
		Assert.DoesNotContain("<nav", (await Renderer.RenderAsync(Issue, 1, "en", "/edit", CancellationToken.None)).Html);
		Assert.DoesNotContain("<nav", (await Renderer.RenderAsync(Issue with
		{
			Text = "{{Eyebrow MAGAZINE}}\n\n{{IssueNavigation Previous=issue}}"
		}, 1, "en", "/edit", CancellationToken.None)).Html);
		Assert.Contains("{{IssueNavigation", new MarkdownPipelineFactory(new TrustedLinkDomainList())
			.RenderUserContentMarkdown("{{IssueNavigation Previous=issue}}"));
	}

	/// <summary>Creates a renderer using the production pipeline and the test infobox configuration.</summary>
	/// <param name="Context">The test database context.</param>
	/// <returns>The renderer used by article pages.</returns>
	private static ArticleRenderer CreateRenderer(WikiWikiWorldDbContext Context) =>
		new(Context, new MarkdownPipelineFactory(new TrustedLinkDomainList()), Options.Create(new SiteConfiguration()), TestInfoboxSchemas.Catalog);

	/// <summary>Runs the shared editor and API checks against a test revision.</summary>
	/// <param name="Revision">The article to check.</param>
	/// <param name="Context">The test database context.</param>
	/// <returns>Any issue navigation save warnings.</returns>
	private static Task<IReadOnlyList<string>> FindWarningsAsync(ArticleRevision Revision, WikiWikiWorldDbContext Context) =>
		IssueNavigationExtension.FindProblemsAsync(Revision.Text, Revision.Type, Revision.UrlSlug, Context,
			new MarkdownPipelineFactory(new TrustedLinkDomainList()).GetPipeline(), 1, "en", CancellationToken.None);

	/// <summary>Creates a current issue revision in the English Magazedia edition.</summary>
	/// <param name="EditorId">The author of the fixture revision.</param>
	/// <param name="Slug">The fixture article slug, also used as its title by default.</param>
	/// <returns>The unsaved article revision.</returns>
	private static ArticleRevision CreateIssue(Guid EditorId, string Slug) => new()
	{
		CanonicalArticleId = Guid.NewGuid(), SiteId = 1, Culture = "en", Title = Slug, UrlSlug = Slug,
		Type = ArticleType.Article, Text = "{{Eyebrow MAGAZINEISSUE}}", IsCurrent = true, CreatedByUserId = EditorId,
		DateCreated = DateTimeOffset.UtcNow, RevisionReason = "Issue navigation test"
	};
}
