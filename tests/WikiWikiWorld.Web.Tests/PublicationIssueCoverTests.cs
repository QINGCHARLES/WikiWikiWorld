using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.MarkdigExtensions;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies that publication facts and cover images have independent rendering and extraction paths.
/// </summary>
public sealed class PublicationIssueCoverTests
{
	/// <summary>
	/// Ensures the infobox renders publication facts only, with no cover carousel or image chrome. No schema is
	/// attached here, so labels are the raw keys in written order.
	/// </summary>
	[Fact]
	public void InfoboxRendersFactsOnly()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new InfoboxExtension()).Build();
		string Html = Markdown.ToHtml(
			"{{PublicationIssueInfobox CoverDate=1993-01 |#| Editor=Alice |#| Editor=Bob}}",
			Pipeline);

		Assert.Contains("<dt>CoverDate</dt><dd>1993-01</dd>", Html);
		Assert.Contains("<dt>Editor</dt><dd>Alice</dd><dt>Editor</dt><dd>Bob</dd>", Html);
		Assert.DoesNotContain("<img", Html);
		Assert.DoesNotContain("carousel", Html);
	}

	/// <summary>
	/// Ensures the standalone carousel owns single-image and multi-image rendering and escapes HTML attributes.
	/// </summary>
	/// <param name="Count">The number of resolved covers.</param>
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	public void StandaloneCarouselKeepsCoverRendering(int Count)
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new CoverCarouselExtension()).Build();
		MarkdownDocument Document = Markdown.Parse("{{CoverCarousel CoverImage=front}}", Pipeline);
		CoverCarouselBlock Block = Document.Descendants<CoverCarouselBlock>().Single();
		for (int i = 0; i < Count; i++)
		{
			Block.CachedCoverImages.Add(new($"/cover-{i}.jpg", $"Cover \"{i}\" & <more>", null));
		}
		using StringWriter Writer = new();
		HtmlRenderer Renderer = new(Writer);
		Pipeline.Setup(Renderer);
		Renderer.Render(Document);
		string Html = Writer.ToString();

		Assert.Contains("cover-carousel", Html);
		Assert.Contains("/cover-0.jpg", Html);
		Assert.Contains("alt=\"Cover &quot;0&quot; &amp; &lt;more&gt;\"", Html);
		Assert.Equal(Count > 1, Html.Contains("class=\"dots\"", StringComparison.Ordinal));
		Assert.DoesNotContain("cover-caption", Html);
		Assert.DoesNotContain("<dl>", Html);
	}

	/// <summary>
	/// Ensures single-cover and multi-cover carousels render HTML-escaped captions when supplied and omit them when absent.
	/// </summary>
	[Fact]
	public void StandaloneCarouselRendersCaptionsWhenPresent()
	{
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
			.Use(new CoverCarouselExtension()).Build();

		MarkdownDocument SingleDoc = Markdown.Parse("{{CoverCarousel CoverImage=front}}", Pipeline);
		CoverCarouselBlock SingleBlock = SingleDoc.Descendants<CoverCarouselBlock>().Single();
		SingleBlock.CachedCoverImages.Add(new("/cover-single.jpg", "Front cover", "Original <1953> & reprint", "/file:cover-single"));

		using StringWriter SingleWriter = new();
		HtmlRenderer SingleRenderer = new(SingleWriter);
		Pipeline.Setup(SingleRenderer);
		SingleRenderer.Render(SingleDoc);
		string SingleHtml = SingleWriter.ToString();

		Assert.Contains("<aside class=\"cover-carousel single\"><figure><a href=\"/file:cover-single\"><img src=\"/cover-single.jpg\" alt=\"Front cover\"></a><figcaption class=\"cover-caption\">Original &lt;1953&gt; &amp; reprint</figcaption></figure></aside>", SingleHtml);

		MarkdownDocument MultiDoc = Markdown.Parse("{{CoverCarousel CoverImage=front}}", Pipeline);
		CoverCarouselBlock MultiBlock = MultiDoc.Descendants<CoverCarouselBlock>().Single();
		MultiBlock.CachedCoverImages.Add(new("/cover-1.jpg", "Cover 1", "2007 reprint", "/file:cover-1"));
		MultiBlock.CachedCoverImages.Add(new("/cover-2.jpg", "Cover 2", null, "/file:cover-2"));

		using StringWriter MultiWriter = new();
		HtmlRenderer MultiRenderer = new(MultiWriter);
		Pipeline.Setup(MultiRenderer);
		MultiRenderer.Render(MultiDoc);
		string MultiHtml = MultiWriter.ToString();

		Assert.Contains("<figure class=\"slide\"><div class=\"slide-media\"><a href=\"/file:cover-1\"><img src=\"/cover-1.jpg\" alt=\"Cover 1\"></a>", MultiHtml);
		Assert.Contains("</div><figcaption class=\"cover-caption\">2007 reprint</figcaption></figure>", MultiHtml);
		Assert.Contains("</div></figure>", MultiHtml);
		Assert.Contains("class=\"dots\"", MultiHtml);
	}

	/// <summary>
	/// Protects listing cover selection from <c>{{CoverCarousel}}</c> directives and ignores infoboxes.
	/// </summary>
	/// <param name="Source">Article source containing directives.</param>
	/// <param name="Expected">The primary file slug, if present.</param>
	[Theory]
	[InlineData("{{CoverCarousel CoverImage=file:front |~| CoverImage=back}}", "front")]
	[InlineData("{{CoverCarousel AltText=Front |#| coverimage=file:front |#| Caption=Caption}}", "front")]
	[InlineData("{{CoverCarousel CoverImage=old |#| CoverImage=front}}", "front")]
	[InlineData("{{CoverCarousel AltText=Empty |~| CoverImage=front}}", "front")]
	[InlineData("{{PublicationIssueInfobox CoverDate=2024}}{{CoverCarousel CoverImage=front}}", "front")]
	[InlineData("{{PublicationIssueInfobox CoverImage=file:legacy |#| CoverDate=2024}}", null)]
	[InlineData("{{PublicationIssueInfobox CoverDate=2024}}", null)]
	[InlineData("{{CoverCarouselExtra CoverImage=front}}", null)]
	[InlineData("{{CoverCarousel CoverImage=unfinished", null)]
	public void ListingsExtractPrimaryCoverFromCoverCarouselOnly(string Source, string? Expected)
	{
		Assert.Equal(Expected, ArticleCoverReference.Extract(Source));
	}

	/// <summary>Warns once per missing reference and accepts only current images on File articles in the article's edition.</summary>
	[Fact]
	public async Task WarnsAboutUnresolvedCoverReferences()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid EditorId = Guid.NewGuid();
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		FileRevision Front = new()
		{
			CanonicalFileId = Guid.NewGuid(), IsCurrent = true, Type = FileType.Image2D, Filename = "front.jpg", MimeType = "image/jpeg",
			RevisionReason = "Test image", SourceAndRevisionReasonCulture = "en", CreatedByUserId = EditorId, DateCreated = Now
		};
		FileRevision Historical = Front with { CanonicalFileId = Guid.NewGuid(), IsCurrent = false };
		FileRevision Deleted = Front with { CanonicalFileId = Guid.NewGuid(), DateDeleted = Now };
		FileRevision Video = Front with { CanonicalFileId = Guid.NewGuid(), Type = FileType.Video, Filename = "video.mp4", MimeType = "video/mp4" };
		Context.FileRevisions.AddRange(Front, Historical, Deleted, Video);
		ArticleRevision Cover = new()
		{
			CanonicalArticleId = Guid.NewGuid(), SiteId = 1, Culture = "en", Title = "Cover", UrlSlug = "cover-the-issue",
			Type = ArticleType.File, Text = "Front cover.", IsCurrent = true, CanonicalFileId = Front.CanonicalFileId,
			CreatedByUserId = EditorId, DateCreated = Now, RevisionReason = "Test cover"
		};
		Context.ArticleRevisions.AddRange(Cover,
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "other-site", SiteId = 2 },
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "other-language", Culture = "ja" },
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "deleted-article", DateDeleted = Now },
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "ordinary-article", Type = ArticleType.Article },
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "old-image", CanonicalFileId = Historical.CanonicalFileId },
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "deleted-image", CanonicalFileId = Deleted.CanonicalFileId },
			Cover with { CanonicalArticleId = Guid.NewGuid(), UrlSlug = "video", CanonicalFileId = Video.CanonicalFileId });
		await Context.SaveChangesAsync();

		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverCarouselExtension()).Build();
		string[] MissingSlugs = ["cover-of-the-issue", "other-site", "other-language", "deleted-article", "ordinary-article", "old-image", "deleted-image", "video"];
		string Items = string.Join(" |~| ", MissingSlugs.Append("cover-of-the-issue").Append("cover-the-issue")
			.Select(Slug => $"CoverImage=file:{Slug} |#| AltText=Cover"));
		string Source = $"Issue text.\n\n{{{{CoverCarousel {Items}}}}}";

		IReadOnlyList<string> Warnings = await CoverCarouselExtension.FindUnresolvedReferencesAsync(
			Source, Context, Pipeline, 1, "en", CancellationToken.None);
		Assert.Equal(MissingSlugs.Select(Slug =>
			$"Line 3: the cover file:{Slug} in {{{{CoverCarousel}}}} has no current image in this site and language. Check the File article's slug or upload its cover."), Warnings);
	}

	/// <summary>Skips database work when the article has no actual carousel reference.</summary>
	[Theory]
	[InlineData("Just prose.")]
	[InlineData("```markdown\n{{CoverCarousel CoverImage=file:example}}\n```")]
	[InlineData("{{CoverCarousel AltText=No file reference}}")]
	public async Task ArticlesWithoutCoverReferencesNeedNoLookup(string Source)
	{
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite("Data Source=:memory:").Options);
		MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().Use(new CoverCarouselExtension()).Build();
		Assert.Empty(await CoverCarouselExtension.FindUnresolvedReferencesAsync(Source, Context, Pipeline, 1, "en", CancellationToken.None));
	}
}
