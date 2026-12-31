using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Pages;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>
/// Verifies shared title matching and the separate snippet rules against the SQLite provider.
/// </summary>
public sealed class ArticleSearchTests : IDisposable
{
	/// <summary>Checks issue identity ahead of newer date and volume matches, retaining date order for broad queries.</summary>
	/// <param name="Query">An issue lookup using one of the supported number markers.</param>
	/// <param name="Title">The stored issue title, with or without a date.</param>
	[Theory]
	[InlineData("1994 #29", "1994 - № 29 - February 1983")]
	[InlineData("1994 No. 29", "1994 - Issue #29")]
	[InlineData("1994 29", "1994 - Issue 29 - February 1983")]
	public void ExactIssueLeadsDownloads(string Query, string Title)
	{
		DownloadableArticle[] Issues =
		[
			new("Paper - Vol. 29 - December 1994", "december", "PDF", 10, 199412, null, ""),
			new("Paper - Vol. 29 - October 1994", "october", "PDF", 10, 199410, null, ""),
			new("1994 - № 290", "longer", "PDF", 10, 200001, null, ""),
			new(Title, "exact", "PDF", 10, 198302, null, "")
		];
		Assert.Equal("exact", ArticleSearchService.SearchDownloads(Query, Issues)[0].Article.UrlSlug);
		Assert.Equal(["december", "october"], ArticleSearchService.SearchDownloads("Paper", Issues).Select(r => r.Article.UrlSlug));
	}

	private readonly SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
	private readonly WikiWikiWorldDbContext Context;
	private readonly Guid EditorId = Guid.NewGuid();

	/// <summary>
	/// Creates an isolated database with an editor who owns the seeded article revisions.
	/// </summary>
	public ArticleSearchTests()
	{
		Connection.Open();
		Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		Context.Database.EnsureCreated();
		Context.Users.Add(new User { Id = EditorId, UserName = "Editor", NormalizedUserName = "EDITOR" });
		Context.SaveChanges();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Context.Dispose();
		Connection.Dispose();
	}

	/// <summary>Verifies when the first page establishes the total without counting matches again.</summary>
	/// <param name="Matches">The number of seeded results, split between title and body matches.</param>
	/// <param name="Requested">The page number supplied by the reader.</param>
	/// <param name="ExpectedPage">The page after clamping to the available results.</param>
	/// <param name="ExpectedRows">The number of rows on that page.</param>
	/// <param name="ExpectCount">Whether SQLite must count matches to determine pagination.</param>
	/// <returns>Completes after checking page boundaries, row order and the database commands.</returns>
	[Theory]
	[InlineData(0, 1, 1, 0, false)]
	[InlineData(1, 0, 1, 1, false)]
	[InlineData(49, 1, 1, 49, false)]
	[InlineData(50, 1, 1, 50, true)]
	[InlineData(51, 1, 1, 50, true)]
	[InlineData(51, 99, 2, 1, true)]
	[InlineData(2, 99, 1, 2, true)]
	public async Task FirstPageCount(int Matches, int Requested, int ExpectedPage, int ExpectedRows, bool ExpectCount)
	{
		for (int i = 0; i < Matches; i++)
		{
			AddArticle($"match-{i}", i % 2 == 0 ? $"Needle {i}" : $"Other {i}", "Needle");
		}
		await Context.SaveChangesAsync();
		List<string> Commands = [];
		await using WikiWikiWorldDbContext SearchContext = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
			.UseSqlite(Connection).LogTo(Commands.Add, [Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.CommandExecuted]).Options);
		using MemoryCache Cache = new(new MemoryCacheOptions());
		SiteResolverService Resolver = new(Options.Create(new SiteConfiguration()), new HttpContextAccessor());
		SearchModel Page = new(SearchContext, new(SearchContext), new(Context, Cache, new()), Resolver) { Q = "Needle" };
		await Page.OnGetAsync(null, Requested, default);
		Assert.Equal(Matches, Page.ResultCount);
		Assert.Equal(ExpectedPage, Page.PageNumber);
		Assert.Equal(Matches > 50 ? 2 : 1, Page.PageCount);
		Assert.Equal(ExpectedRows, Page.SearchResults.Count);
		Assert.Equal(ExpectCount, Commands.Any(c => c.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase)));
		Assert.Equal(await new ArticleSearchService(Context).SearchAsync("Needle", default, (ExpectedPage - 1) * 50, 50), Page.SearchResults);
	}

	/// <summary>Protects the order shared by suggestions, downloads and full results for subject searches.</summary>
	/// <returns>A task that completes after testing a dedicated feature against newer passing mentions.</returns>
	[Fact]
	public async Task RepeatedSubjectOutranksIncidentalMentions()
	{
		DownloadableArticle[] Issues =
		[
			new("Paper - May", "may", "PDF", 10, 202005, null, "Aliens arrive."),
			new("Paper - April", "april", "PDF", 10, 202004, null, "A review of Alien."),
			new("Paper - January", "january", "PDF", 10, 202001, null, "Alien on set. Filming Alien.")
		];
		foreach (DownloadableArticle Issue in Issues) AddArticle(Issue.UrlSlug, Issue.Title, Issue.Prose);
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		const string Query = "paper alien";
		Assert.Equal("/january", (await Search.SuggestAsync(Query, default))[0].Path);
		Assert.Equal("/april", Assert.Single(await Search.SearchAsync(Query, default, 1, 1)).Path);
		Assert.Equal("january", ArticleSearchService.SearchDownloads(Query, Issues)[0].Article.UrlSlug);
	}

	/// <summary>Checks omitted articles and double quotes without broadening a subject to unrelated magazines.</summary>
	/// <param name="Publication">The reader's spelling of the magazine name.</param>
	/// <returns>A task that completes after checking both SQLite surfaces, counts and the download list.</returns>
	[Theory]
	[InlineData("E Ticket")]
	[InlineData("the e ticket")]
	[InlineData("The \"E\" Ticket")]
	[InlineData("“E” Ticket")]
	[InlineData("Face")]
	public async Task IssueSubjectAllowsPublicationVariants(string Publication)
	{
		string Query = $"{Publication} Tony Baxter";
		string Title = Publication == "Face" ? "The Face" : "The \"E\" Ticket";
		DownloadableArticle Issue = new($"{Title} - № 46", "feature", "PDF", 10, 200906, null, "Interview with Tony Baxter.");
		AddArticle(Issue.UrlSlug, Issue.Title, Issue.Prose);
		AddArticle("hidden", $"{Title} - № 45", "{{Citation title=Tony Baxter}}");
		AddArticle("other", $"{Title} Extra - № 46", Issue.Prose);
		AddArticle("unrelated", "Ticket - № 46", Issue.Prose);
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal(1, await Search.CountAsync(Query, default));
		Assert.Equal("/feature", Assert.Single(await Search.SearchAsync(Query, default)).Path);
		Assert.Contains("Tony Baxter", Assert.Single(await Search.SuggestAsync(Query, default)).Snippet);
		Assert.Contains("Tony Baxter", Assert.Single(ArticleSearchService.SearchDownloads(Query, [Issue])).Snippet);
	}

	/// <summary>Verifies that optional edition punctuation keeps the country and literal subject intact.</summary>
	/// <param name="Publication">A reader spelling of the same regional edition.</param>
	/// <returns>Completes after checking the SQLite queries and the download list.</returns>
	[Theory]
	[InlineData("Vogue USA")]
	[InlineData("Vogue (USA)")]
	[InlineData("vogue usa")]
	public async Task EditionSubjectKeepsCountryAndSubjectPunctuation(string Publication)
	{
		string Query = $"{Publication} Portrait (Part II)";
		DownloadableArticle Feature = new("Vogue (USA) - November 2017", "feature", "PDF", 10, 201711, null, "Portrait (Part II) appeared here.");
		DownloadableArticle Other = Feature with { Title = "Vogue (UK) - November 2017", UrlSlug = "other" };
		AddArticle(Feature.UrlSlug, Feature.Title, Feature.Prose);
		AddArticle(Other.UrlSlug, Other.Title, Other.Prose);
		AddArticle("partial", "Vogue (USA) - May 2017", "Portrait Part II appeared here.");
		AddArticle("hidden", "Vogue (USA) - July 2017", "{{Citation title=Portrait (Part II)}}");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal(1, await Search.CountAsync(Query, default));
		Assert.Equal("/feature", Assert.Single(await Search.SearchAsync(Query, default)).Path);
		Assert.Contains("Portrait (Part II)", Assert.Single(await Search.SuggestAsync(Query, default)).Snippet);
		Assert.Contains("Portrait (Part II)", Assert.Single(ArticleSearchService.SearchDownloads(Query, [Feature, Other])).Snippet);
	}

	/// <summary>Combines a cover date in the title with a person in the visible issue text.</summary>
	/// <param name="Query">The edition, name and date as entered in the search box.</param>
	/// <returns>Completes after checking results, snippets, counts and the downloads filter.</returns>
	[Theory]
	[InlineData("Vogue UK Dakota Johnson 2016")]
	[InlineData("Vogue (UK) 2016 Dakota Johnson")]
	[InlineData("Vogue UK Dakota Johnson february 2016")]
	[InlineData("Vogue UK February 2016 Dakota Johnson")]
	public async Task IssueSubjectWithCoverDate(string Query)
	{
		DownloadableArticle Feature = new("Vogue (UK) - February 2016", "feature", "PDF", 10, 201602, null, "An interview with Dakota Johnson.");
		DownloadableArticle[] Issues =
		[
			Feature,
			Feature with { Title = "Vogue (USA) - February 2016", UrlSlug = "us" },
			Feature with { Title = "Vogue (UK) - February 2017", UrlSlug = "later" },
			Feature with { Title = "Vogue (UK) - № 2016 - February 2018", UrlSlug = "number" },
			Feature with { Title = "Vogue (UK) - February 2016", UrlSlug = "partial", Prose = "Dakota and Johnson." }
		];
		foreach (DownloadableArticle Issue in Issues)
		{
			AddArticle(Issue.UrlSlug, Issue.Title, Issue.Prose);
		}
		AddArticle("hidden", Feature.Title, "{{Citation title=Dakota Johnson}}");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal(1, await Search.CountAsync(Query, default));
		Assert.Equal("/feature", Assert.Single(await Search.SearchAsync(Query, default)).Path);
		Assert.Contains("Dakota Johnson", Assert.Single(await Search.SuggestAsync(Query, default)).Snippet);
		Assert.Contains("Dakota Johnson", Assert.Single(ArticleSearchService.SearchDownloads(Query, Issues)).Snippet);
	}

	/// <summary>Checks that a year alone can return two months but selecting a month narrows the results.</summary>
	/// <returns>Completes after checking the two dates and a numbered issue in the same publication.</returns>
	[Fact]
	public async Task SubjectMonthRestrictsIssueYear()
	{
		AddArticle("spring", "Cinefex - № 1 - March 1980", "Effects by John Dykstra.");
		AddArticle("summer", "Cinefex - № 2 - August 1980", "Effects by John Dykstra.");
		AddArticle("number", "Cinefex - № 1980", "Effects by John Dykstra.");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal(2, await Search.CountAsync("Cinefex John Dykstra 1980", default));
		Assert.Equal("/summer", Assert.Single(await Search.SearchAsync("Cinefex John Dykstra August 1980", default)).Path);
		Assert.Empty(await Search.SearchAsync("Cinefex April 1980 John Dykstra", default));
		IReadOnlyList<ArticleSearchResult> Numbered = await Search.SearchAsync("Cinefex #1980", default);
		Assert.Equal("/number", Numbered[0].Path);
		Assert.All(Numbered, Result => Assert.True(Result.IsTitleMatch));
	}

	/// <summary>Verifies that shortening the publication name preserves the requested season and year.</summary>
	/// <returns>Completes after checking database results and in-memory download suggestions.</returns>
	[Fact]
	public async Task DatedSubjectWithPublicationShorthand()
	{
		const string Query = "4 Wheel and Off Road Sahara Winter 2013";
		DownloadableArticle Winter = new("4-Wheel & Off-Road - Winter 2013", "winter", "PDF", 10, 201312, null, "A Sahara expedition.");
		DownloadableArticle Summer = Winter with { Title = "4-Wheel & Off-Road - Summer 2013", UrlSlug = "summer" };
		AddArticle(Winter.UrlSlug, Winter.Title, Winter.Prose);
		AddArticle(Summer.UrlSlug, Summer.Title, Summer.Prose);
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal("/winter", Assert.Single(await Search.SearchAsync(Query, default)).Path);
		Assert.Equal("/winter", Assert.Single(await Search.SuggestAsync(Query, default)).Path);
		Assert.Contains("Sahara", Assert.Single(ArticleSearchService.SearchDownloads(Query, [Winter, Summer])).Snippet);
	}

	/// <summary>Exercises multiword publication shorthands and preserves literal subject punctuation.</summary>
	/// <param name="Name">The publication name used in stored titles.</param>
	/// <param name="Short">The reader's spelling.</param>
	/// <returns>Completes after checking counts, results, suggestions and downloads.</returns>
	[Theory]
	[InlineData("The Lion King: A Nature Fun and Learn Series", "The Lion King")]
	[InlineData("4-Wheel & Off-Road", "4 Wheel and Off Road")]
	[InlineData("Compute!'s Gazette", "Compute's Gazette")]
	public async Task UniquePublicationShorthand(string Name, string Short)
	{
		string Query = $"{Short} Silver (Part II)";
		DownloadableArticle Issue = new($"{Name} - № 3", "feature", "PDF", 10, 201711, null, "Read Silver (Part II) here.");
		AddArticle(Issue.UrlSlug, Issue.Title, Issue.Prose);
		AddArticle("hidden", $"{Name} - № 4", "{{Citation title=Silver (Part II)}}");
		AddArticle("similar", $"{Name} - № 5", "Silver Part II");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal(1, await Search.CountAsync(Query, default));
		Assert.Equal("/feature", Assert.Single(await Search.SearchAsync(Query, default)).Path);
		Assert.Contains("Silver (Part II)", Assert.Single(await Search.SuggestAsync(Query, default)).Snippet);
		Assert.Contains("Silver (Part II)", Assert.Single(ArticleSearchService.SearchDownloads(Query, [Issue])).Snippet);
	}

	/// <summary>Prevents a shortened title from selecting multiple series or overriding an exact publication.</summary>
	/// <returns>Completes after checking ambiguous and explicit publication searches.</returns>
	[Fact]
	public async Task AmbiguousPublicationShorthand()
	{
		AddArticle("first", "City Life: Sports - № 1", "Ballooning");
		AddArticle("second", "City Life: Leisure - № 1", "Ballooning");
		AddArticle("exact", "Night Life - № 1", "Ballooning");
		AddArticle("longer", "Night Life: Sports - № 1", "Ballooning");
		AddArticle("edition", "Town Life: Monthly (USA) - № 1", "Ballooning");
		AddArticle("initials", "AR: Absolute Return - № 1", "Ballooning");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Empty(await Search.SearchAsync("City Life Ballooning", default));
		Assert.Empty(await Search.SearchAsync("AR Ballooning", default));
		Assert.Empty(await Search.SearchAsync("Town Life Ballooning", default));
		Assert.Equal("/exact", Assert.Single(await Search.SearchAsync("Night Life Ballooning", default)).Path);
		Assert.Equal("/first", Assert.Single(await Search.SearchAsync("City Life: Sports Ballooning", default)).Path);
	}

	/// <summary>Checks quote variants in scoped searches without losing punctuation or exposing metadata.</summary>
	/// <param name="Phrase">The subject as entered by the reader.</param>
	/// <param name="Printed">The corresponding words from the issue.</param>
	/// <returns>A task that verifies matching and original excerpts on all three surfaces.</returns>
	[Theory]
	[InlineData("Pan’s Labyrinth", "Pan's Labyrinth")]
	[InlineData("Pan's Labyrinth", "Pan’s Labyrinth")]
	[InlineData("Behind the Lines of ‘Enemy Mine’", "Behind the Lines of 'Enemy Mine'")]
	public async Task IssueSubjectsPreserveOriginalQuotes(string Phrase, string Printed)
	{
		string Query = $"Cinefex {Phrase}";
		DownloadableArticle Issue = new("Cinefex - April", "april", "PDF", 10, 200704, null, $"Feature on {Printed}.");
		AddArticle(Issue.UrlSlug, Issue.Title, Issue.Prose);
		AddArticle("hidden", "Cinefex - May", "{{Citation title=" + Printed + "}}");
		AddArticle("other", "Other - April", Issue.Prose);
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		Assert.Equal(1, await Search.CountAsync(Query, default));
		Assert.Contains(Printed, Assert.Single(await Search.SearchAsync(Query, default)).Snippet);
		Assert.Contains(Printed, Assert.Single(await Search.SuggestAsync(Query, default)).Snippet);
		Assert.Contains(Printed, Assert.Single(ArticleSearchService.SearchDownloads(Query, [Issue])).Snippet);
	}

	/// <summary>Checks title priority, scoped visible prose, paging and deduplication on SQLite.</summary>
	/// <returns>A task that completes after both search surfaces and the count have been compared.</returns>
	[Fact]
	public async Task PublicationAndSubjectMatchAcrossTitleAndProse()
	{
		AddArticle("title", "The Face Daft Punk");
		AddArticle("issue", "The Face - February 2001", "On the cover, **Daft Punk** wear helmets.");
		AddArticle("hidden", "The Face - March 2001", "{{Citation title=Daft Punk}}");
		AddArticle("other", "Another - February 2001", "Daft Punk");
		AddArticle("both", "The Face - May 2001", "The Face Daft Punk retrospective");
		AddArticle("generic", "Music", "The Face Daft Punk review");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		const string Query = "the face daft punk";
		IReadOnlyList<ArticleSearchResult> Results = await Search.SearchAsync(Query, default);
		Assert.Equal(4, await Search.CountAsync(Query, default));
		Assert.Equal(["/title", "/both", "/issue", "/generic"], Results.Select(r => r.Path));
		Assert.Contains("Daft Punk", Results[2].Snippet);
		Assert.Equal(Results[2], Assert.Single(await Search.SearchAsync(Query, default, 2, 1)));
		Assert.Equal(Results.Select(r => r.Path), (await Search.SuggestAsync(Query, default)).Select(r => r.Path));
	}

	/// <summary>Ensures a number cannot mark part of an encoded apostrophe or introduce markup.</summary>
	[Fact]
	public void HighlightEncodesOriginalTextAroundPrintedDigits()
	{
		Assert.Equal("&lt;&#39;<mark>٣٩</mark>&gt;", ArticleSearchService.Highlight("<'٣٩>", "39"));
		Assert.Equal("<mark>&lt;１２７&gt;</mark>", ArticleSearchService.Highlight("<１２７>", "<127>"));
	}

	/// <summary>Checks numeric equivalence without rewriting titles or broadening issue ranges.</summary>
	/// <param name="Name">The printed publication name.</param>
	/// <param name="Printed">The stored issue digits.</param>
	/// <param name="Typed">The same number entered with a different keyboard.</param>
	/// <returns>Completion after SQLite and download results have been compared.</returns>
	[Theory]
	[InlineData("Cinefex", "127", "１２７")]
	[InlineData("シネフェックス", "１２７", "127")]
	[InlineData("سينيفكس", "١٢٧", "127")]
	[InlineData("Cinefex", "127", "١٢٧")]
	[InlineData("Cinefex", "۱۲۷", "１２７")]
	[InlineData("[A]*?_%", "１２７", "١٢٧")]
	public async Task IssueDigitsMatchAcrossKeyboards(string Name, string Printed, string Typed)
	{
		string Title = $"{Name} - № {Printed}";
		DownloadableArticle Issue = new(Title, "target", "PDF", 10, 201110, null, "");
		List<DownloadableArticle> Downloads = [Issue];
		AddArticle("target", Title);
		foreach (string Suffix in new[] { "0", "٠", ".5", "-128" })
		{
			string Slug = $"other-{Downloads.Count}";
			AddArticle(Slug, Title + Suffix);
			Downloads.Add(Issue with { Title = Title + Suffix, UrlSlug = Slug });
		}
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);
		foreach (string Query in new[] { $"{Name} {Typed}", $"{Name} No. {Typed}", $"{Name} - № {Typed}" })
		{
			Assert.Equal(1, await Search.CountAsync(Query, default));
			Assert.Equal(Title, Assert.Single(await Search.SearchAsync(Query, default)).Title);
			Assert.Equal(Title, Assert.Single(await Search.SuggestAsync(Query, default)).Title);
			Assert.Equal(Title, Assert.Single(ArticleSearchService.SearchDownloads(Query, Downloads)).Article.Title);
		}
		Assert.Contains(await Search.SearchAsync(Typed, default), r => r.Title == Title);
		Assert.Contains(await Search.SuggestAsync(Typed, default), r => r.Title == Title);
		Assert.Contains(ArticleSearchService.SearchDownloads(Typed, Downloads), r => r.Article.Title == Title);
		Assert.Equal($"<mark>{Printed}</mark>", ArticleSearchService.Highlight(Printed, Typed));
	}

	/// <summary>
	/// Verifies issue shorthand identifies the same title in both search surfaces, with a whole-number match and
	/// a single result even when the article body contains the query.
	/// </summary>
	/// <param name="Query">A reader's spelling of the publication and issue number.</param>
	/// <returns>A task that completes when both result sets have been checked.</returns>
	[Theory]
	[InlineData("cinefex 127")]
	[InlineData("Cinefex #127")]
	[InlineData("Cinefex No. 127")]
	[InlineData("Cinefex № 127")]
	[InlineData("Cinefex - № 127")]
	public async Task NumberedIssueMatchesOnceInBothSearchSurfaces(string Query)
	{
		AddArticle("cinefex-127", "Cinefex - № 127 - October 2011", "Body text. {{Citation title=Cinefex № 127}}");
		AddArticle("cinefex-1270", "Cinefex - № 1270 - October 2012");
		AddArticle("cinefex-127-128", "Cinefex - № 127-128");
		AddArticle("other-publication-127", "Other Publication - № 127");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);

		ArticleSearchResult Suggestion = Assert.Single(await Search.SuggestAsync(Query, default));
		Assert.Equal("/cinefex-127", Suggestion.Path);
		Assert.True(Suggestion.IsTitleMatch);
		Assert.Equal(Suggestion, Assert.Single(await Search.SearchAsync(Query, default)));
	}

	/// <summary>
	/// Checks designated number formats, title boundaries, and literal SQL wildcard handling in publication names.
	/// </summary>
	/// <param name="Query">The publication and printed issue number.</param>
	/// <param name="Slug">The slug of the sole expected issue.</param>
	/// <returns>A task that completes when both result sets have been checked.</returns>
	[Theory]
	[InlineData("Apartamento 01", "apartamento")]
	[InlineData("Outlander 02", "outlander")]
	[InlineData("Inked 2", "inked")]
	[InlineData("Cinefex 16.5", "cinefex-decimal")]
	[InlineData("Cinefex 12-13", "cinefex-double")]
	[InlineData("100%_Magazine 8", "literal")]
	public async Task MatchesDocumentedIssueDesignations(string Query, string Slug)
	{
		AddArticle("apartamento", "Apartamento - Issue #01 - Spring/Summer 2008");
		AddArticle("outlander", "Outlander - Issue 02 - March 2015");
		AddArticle("inked", "Inked - Issue 2 - 2023");
		AddArticle("cinefex-decimal", "Cinefex - № 16.5");
		AddArticle("cinefex-double", "Cinefex - № 12-13");
		AddArticle("literal", "100%_Magazine - № 8");
		AddArticle("wildcard", "100 Percent Magazine - № 8");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);

		Assert.Equal(Slug, Assert.Single(await Search.SuggestAsync(Query, default)).UrlSlug);
		Assert.Equal(Slug, Assert.Single(await Search.SearchAsync(Query, default)).UrlSlug);
	}

	/// <summary>
	/// Checks the issue's priority over incidental mentions and verifies that only full search returns a
	/// citation-only body match.
	/// </summary>
	/// <returns>A task that completes when both result orders have been checked.</returns>
	[Fact]
	public async Task RanksIssuesAmongTitleMatchesAndKeepsBodySnippetRules()
	{
		AddArticle("issue", "Cinefex - № 127", "{{Citation title=Cinefex № 127}}");
		AddArticle("exact", "Cinefex № 127");
		AddArticle("prefix", "Cinefex № 127 supplement");
		AddArticle("mention", "Skinny Steve VFX breakdown (Cinefex № 127)", Type: ArticleType.File);
		AddArticle("prose", "Film effects", "Published in Cinefex № 127.");
		AddArticle("citation", "Bibliography", "{{Citation title=Cinefex № 127}}");
		await Context.SaveChangesAsync();
		ArticleSearchService Search = new(Context);

		IReadOnlyList<ArticleSearchResult> Suggestions = await Search.SuggestAsync("Cinefex № 127", default);
		IReadOnlyList<ArticleSearchResult> FullResults = await Search.SearchAsync("Cinefex № 127", default);
		Assert.Equal(["exact", "prefix", "issue", "mention", "prose"], Suggestions.Select(Result => Result.UrlSlug));
		Assert.Equal(["exact", "prefix", "issue", "mention", "citation", "prose"], FullResults.Select(Result => Result.UrlSlug));
		Assert.Equal("Published in Cinefex № 127.", Suggestions[^1].Snippet);
		Assert.Null(FullResults[^2].Snippet);
	}

	/// <summary>
	/// Stages a current English article revision with the requested title and optional body.
	/// </summary>
	/// <param name="Slug">The revision's route slug.</param>
	/// <param name="Title">The stored search title.</param>
	/// <param name="Text">The wiki source, including any citation markup.</param>
	/// <param name="Type">The article type used by search ranking.</param>
	private void AddArticle(string Slug, string Title, string Text = "", ArticleType Type = ArticleType.Article)
	{
		Context.ArticleRevisions.Add(new ArticleRevision
		{
			CanonicalArticleId = Guid.NewGuid(),
			SiteId = 1,
			Culture = "en",
			Title = Title,
			UrlSlug = Slug,
			Type = Type,
			Text = Text,
			IsCurrent = true,
			RevisionReason = "Seeded",
			CreatedByUserId = EditorId,
			DateCreated = DateTimeOffset.UtcNow
		});
	}
}
