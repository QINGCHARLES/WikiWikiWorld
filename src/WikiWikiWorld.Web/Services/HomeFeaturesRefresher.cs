using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Infrastructure;
using WikiWikiWorld.Web.MarkdigExtensions;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Prepares the charts, editor's pick, "This week in" issues, Talk topics and shelf of each configured Magazedia edition in the
/// background, so no visitor waits while the whole catalogue's titles are read.
/// </summary>
/// <remarks>
/// Runs at startup and every <see cref="RefreshInterval"/>. Until an edition's first round finishes its home page
/// leaves these sections out; a failed round is logged and keeps the previous result. Anything whose page or cover no
/// longer resolves is skipped.
/// </remarks>
/// <param name="ScopeFactory">Creates a short-lived scope, and with it a database context, for each round.</param>
/// <param name="Options">Each edition's hand-picked lists.</param>
/// <param name="Logger">Records failed rounds.</param>
public sealed class HomeFeaturesRefresher(
	IServiceScopeFactory ScopeFactory,
	IOptionsMonitor<HomePageOptions> Options,
	ILogger<HomeFeaturesRefresher> Logger) : BackgroundService
{
	/// <summary>How long a result is shown before it is prepared again.</summary>
	private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(30);

	/// <summary>The most years offered on the "This week in" slider.</summary>
	private const int MaxAnniversaries = 13;

	/// <summary>The candidates tried for each year, since some have no usable cover.</summary>
	private const int CandidatesPerYear = 4;

	/// <summary>The days either side of today that count as this week.</summary>
	private const int DaysAround = 3;

	/// <summary>The category whose members never appear under "This week in", where nobody has checked the cover.</summary>
	private const string AdultCategorySlug = "adult";

	private readonly ConcurrentDictionary<string, HomeFeatures> FeaturesByCulture = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Gets the most recent result for a Magazedia edition.</summary>
	/// <param name="Culture">The edition's content culture.</param>
	/// <returns>The sections' content, or <see langword="null"/> when the edition has none or is not ready yet.</returns>
	public HomeFeatures? GetFeatures(string Culture) => FeaturesByCulture.GetValueOrDefault(Culture);

	/// <summary>Prepares every edition straight away and then on each tick until the application stops.</summary>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>A task that completes once the application stops.</returns>
	protected override async Task ExecuteAsync(CancellationToken CancellationToken)
	{
		using PeriodicTimer Timer = new(RefreshInterval);
		try
		{
			do
			{
				foreach ((string Culture, HomeEditionOptions Edition) in Options.CurrentValue.Editions)
				{
					await RefreshAsync(Culture, Edition, CancellationToken);
				}
			}
			while (await Timer.WaitForNextTickAsync(CancellationToken));
		}
		catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
		{
			// Stopping.
		}
	}

	/// <summary>Prepares one edition, keeping its previous result if anything fails.</summary>
	/// <param name="Culture">The edition's content culture.</param>
	/// <param name="Edition">The edition's hand-picked lists.</param>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>A task that completes once the edition is ready or has failed.</returns>
	private async Task RefreshAsync(string Culture, HomeEditionOptions Edition, CancellationToken CancellationToken)
	{
		try
		{
			await using AsyncServiceScope Scope = ScopeFactory.CreateAsyncScope();
			WikiWikiWorldDbContext Context = Scope.ServiceProvider.GetRequiredService<WikiWikiWorldDbContext>();
			FeaturesByCulture[Culture] = await BuildAsync(Context, Culture, Edition, CancellationToken);
		}
		catch (Exception Exception) when (Exception is not OperationCanceledException || !CancellationToken.IsCancellationRequested)
		{
			Logger.LogError(Exception, "Preparing the {Culture} home page sections failed; the previous ones stay until the next round.", Culture);
		}
	}

	/// <summary>Reads the catalogue once and builds every section from it.</summary>
	/// <param name="Context">The round's database context.</param>
	/// <param name="Culture">The edition's content culture.</param>
	/// <param name="Edition">The edition's hand-picked lists.</param>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>The edition's sections.</returns>
	private async Task<HomeFeatures> BuildAsync(WikiWikiWorldDbContext Context, string Culture, HomeEditionOptions Edition, CancellationToken CancellationToken)
	{
		IQueryable<ArticleRevision> Articles = Context.ArticleRevisions
			.AsNoTracking()
			.Where(x => x.SiteId == MagazediaIdentity.SiteId && x.Culture == Culture && x.Type == ArticleType.Article
				&& x.IsCurrent && x.DateDeleted == null);
		// Slug and title come straight from the sitemap index, so no article text is read.
		List<ArticleName> Names = await Articles.Select(x => new ArticleName(x.UrlSlug, x.Title)).ToListAsync(CancellationToken);

		DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
		ILookup<int, AnniversaryCandidate> Candidates = FindAnniversaries(Names, Today);
		string[] CandidateSlugs = [.. Candidates.SelectMany(x => x).Select(x => x.Name.UrlSlug)];
		HashSet<string> SafeSlugs = [.. await Articles
			.Where(x => CandidateSlugs.Contains(x.UrlSlug) && !x.CategoryMemberships.Any(m => m.CategorySlug == AdultCategorySlug))
			.Select(x => x.UrlSlug)
			.ToListAsync(CancellationToken)];

		var Topics = await LoadTopicsAsync(Context, Articles, Edition, CancellationToken);
		string[] ShelfSlugs = Edition.Shelf is { } Row ? [.. Row.Before, .. Row.After] : [];
		Dictionary<string, HomeIssue> Issues = await LoadIssuesAsync(Context, Articles, Culture,
			[.. SafeSlugs, .. Edition.MostRead, .. Edition.MostDownloaded, .. Edition.EditorsPicks.Select(x => x.Issue), .. ShelfSlugs, .. Topics.Select(x => x.ArticleSlug)],
			CancellationToken);

		HomeEditorsPick? EditorsPick = ChooseEditorsPick(Edition, Names, Issues, Today);
		if (EditorsPick is not null)
		{
			EditorsPick = await AddTitleAsync(Context, Articles, Culture, EditorsPick, CancellationToken);
		}

		(List<HomeAnniversary> Anniversaries, int Featured) = ChooseAnniversaries(Candidates, SafeSlugs, Issues, Today);
		return new HomeFeatures(
			Edition.ChartYear,
			BuildChart(Edition.MostRead),
			BuildChart(Edition.MostDownloaded),
			EditorsPick,
			Anniversaries,
			Featured,
			[.. Topics.Where(x => Issues.ContainsKey(x.ArticleSlug)).Select(x => x.Build(Issues[x.ArticleSlug]))],
			BuildShelf(Edition.Shelf));

		List<HomeIssue> BuildChart(string[] Slugs) =>
			[.. Slugs.Where(Issues.ContainsKey).Select(Slug => Edition.ExplicitCovers.Contains(Slug) ? Issues[Slug] with { Cover = null } : Issues[Slug])];

		HomeShelf? BuildShelf(HomeShelfOptions? Shelf)
		{
			// The gap has been filled: someone added the missing issue.
			if (Shelf is null || Names.Any(x => x.UrlSlug.StartsWith(Shelf.MissingSlugPrefix, StringComparison.Ordinal)))
			{
				return null;
			}

			List<HomeIssue> Before = [.. Shelf.Before.Where(Issues.ContainsKey).Select(x => Issues[x])];
			List<HomeIssue> After = [.. Shelf.After.Where(Issues.ContainsKey).Select(x => Issues[x])];
			return Before.Count > 0 && After.Count > 0 ? new(Before, After, Shelf.MissingNumber, Shelf.MissingDate) : null;
		}
	}

	/// <summary>Chooses the editor's pick for the current week, which changes on Mondays (UTC).</summary>
	/// <param name="Edition">The edition's hand-picked lists.</param>
	/// <param name="Names">Every article in the edition.</param>
	/// <param name="Issues">Issues whose cover resolved, by slug.</param>
	/// <param name="Today">Today's date.</param>
	/// <returns>
	/// The week's pick, or the next one along whose cover and article both exist; <see langword="null"/> before the
	/// first week or when none is usable.
	/// </returns>
	internal static HomeEditorsPick? ChooseEditorsPick(HomeEditionOptions Edition, List<ArticleName> Names, Dictionary<string, HomeIssue> Issues, DateOnly Today)
	{
		HomeEditorsPickOptions[] Picks = Edition.EditorsPicks;
		int DaysSinceStart = Today.DayNumber - Edition.EditorsPicksStart.DayNumber;
		if (Picks.Length == 0 || DaysSinceStart < 0) return null;

		int Week = DaysSinceStart / 7 % Picks.Length;
		foreach (HomeEditorsPickOptions Pick in Picks.Skip(Week).Concat(Picks.Take(Week)))
		{
			if (Issues.TryGetValue(Pick.Issue, out HomeIssue? Issue) && Names.Any(x => x.UrlSlug == Pick.ReadSlug))
			{
				return new(Issue, Pick.Reason, Pick.ReadSlug, Pick.ReadLabel)
				{
					Run = !string.IsNullOrWhiteSpace(Pick.RunLabel) && Names.Any(x => x.UrlSlug == Pick.RunSlug)
						? (Pick.RunSlug, Pick.RunLabel) : null
				};
			}
		}

		return null;
	}

	/// <summary>Adds the title that the picked issue's own article shows, logo included.</summary>
	/// <param name="Context">The round's database context.</param>
	/// <param name="Articles">The edition's current articles.</param>
	/// <param name="Culture">The edition's content culture.</param>
	/// <param name="Pick">The chosen pick.</param>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>The pick with its title; an article without a display title gets its publication above the rest of its name.</returns>
	private static async Task<HomeEditorsPick> AddTitleAsync(
		WikiWikiWorldDbContext Context, IQueryable<ArticleRevision> Articles, string Culture, HomeEditorsPick Pick, CancellationToken CancellationToken)
	{
		string? DisplayTitle = await Articles
			.Where(x => x.UrlSlug == Pick.Issue.UrlSlug)
			.Select(x => x.DisplayTitle)
			.FirstOrDefaultAsync(CancellationToken);
		string PlainTitle = $"{Pick.Issue.Publication}\n{Pick.Issue.Issue}";
		Dictionary<string, DisplayTitleHelper.ResolvedLogoFile> Logos = await DisplayTitleHelper.LoadLogosAsync(
			[DisplayTitle], Context, MagazediaIdentity.SiteId, Culture, CancellationToken);
		// A logo sizes itself, so only lines of text count towards the length that home-features.css fits to the column.
		int LongestLine = (string.IsNullOrWhiteSpace(DisplayTitle) ? PlainTitle : DisplayTitle)
			.Split('\n', StringSplitOptions.TrimEntries)
			.Where(x => !x.StartsWith("[[", StringComparison.Ordinal))
			.Select(x => x.Length)
			.DefaultIfEmpty()
			.Max();
		return Pick with
		{
			TitleHtml = DisplayTitleHelper.RenderHtml(DisplayTitle, PlainTitle, Logos, Culture),
			TitleFitStyle = $"--title-line-chars: {Math.Max(1, LongestLine)}; {DisplayTitleHelper.BuildFitStyle(DisplayTitle, PlainTitle)}"
		};
	}

	/// <summary>Finds a few issues for each earlier year dated this week or, failing that, this month.</summary>
	/// <param name="Names">Every article in the edition.</param>
	/// <param name="Today">Today's date.</param>
	/// <returns>Up to <see cref="CandidatesPerYear"/> issues of different publications per year, in an order that changes daily.</returns>
	private static ILookup<int, AnniversaryCandidate> FindAnniversaries(List<ArticleName> Names, DateOnly Today)
	{
		// Seeded by the day, so everyone sees the same issues until tomorrow.
		Random Daily = new(Today.DayNumber);
		List<AnniversaryCandidate> Matches = [];
		foreach (ArticleName Name in Names.OrderBy(x => x.UrlSlug, StringComparer.Ordinal))
		{
			if (IssueCoverDate.FromTitle(Name.Title) is not { } Date)
			{
				continue;
			}

			// Measured from the year the issue starts in or ends in, so an issue spanning New Year matches from both sides.
			foreach (int Year in new[] { Date.Start.Year, Date.End.Year }.Distinct())
			{
				if (Year >= Today.Year)
				{
					continue;
				}

				DateOnly Anniversary = Today.AddYears(Year - Today.Year);
				bool IsThisWeek = !Date.IsWholeMonth && Date.Start <= Anniversary.AddDays(DaysAround) && Date.End >= Anniversary.AddDays(-DaysAround);
				if (IsThisWeek || (Date.IsWholeMonth && Date.Start.Month == Today.Month))
				{
					Matches.Add(new(Year, Date.IsWholeMonth, Name, Daily.Next()));
					break;
				}
			}
		}

		return Matches
			.GroupBy(x => x.Year)
			.SelectMany(Year => Year
				.OrderBy(x => x.IsWholeMonth)
				.ThenBy(x => x.DailyOrder)
				.DistinctBy(x => x.Name.Publication)
				.Take(CandidatesPerYear))
			.ToLookup(x => x.Year);
	}

	/// <summary>Chooses the years for the slider, one issue each, and the year it opens on.</summary>
	/// <param name="Candidates">The dated issues by year.</param>
	/// <param name="SafeSlugs">The candidates outside the adult category.</param>
	/// <param name="Issues">Issues whose cover resolved, by slug.</param>
	/// <param name="Today">Today's date.</param>
	/// <returns>The chosen issues, oldest first, and the index of the roundest anniversary.</returns>
	private static (List<HomeAnniversary> Anniversaries, int Featured) ChooseAnniversaries(
		ILookup<int, AnniversaryCandidate> Candidates, HashSet<string> SafeSlugs, Dictionary<string, HomeIssue> Issues, DateOnly Today)
	{
		List<AnniversaryCandidate> Chosen = [.. Candidates
			.Select(Year => Year.FirstOrDefault(x => SafeSlugs.Contains(x.Name.UrlSlug) && Issues.ContainsKey(x.Name.UrlSlug)))
			.OfType<AnniversaryCandidate>()
			.OrderBy(x => x.IsWholeMonth)
			.ThenBy(x => Roundness(Today.Year - x.Year))
			.ThenBy(x => x.DailyOrder)
			.Take(MaxAnniversaries)];
		int FeaturedYear = Chosen.FirstOrDefault()?.Year ?? 0;
		Chosen.Sort((a, b) => a.Year.CompareTo(b.Year));
		return ([.. Chosen.Select(x => new HomeAnniversary(x.Year, x.IsWholeMonth, Issues[x.Name.UrlSlug]))],
			Math.Max(0, Chosen.FindIndex(x => x.Year == FeaturedYear)));
	}

	/// <summary>Ranks how round an anniversary is.</summary>
	/// <param name="YearsAgo">The years since the cover date.</param>
	/// <returns>0 for a multiple of 50 years, rising to 4 for no round number.</returns>
	private static int Roundness(int YearsAgo) => YearsAgo switch
	{
		_ when YearsAgo % 50 == 0 => 0,
		_ when YearsAgo % 25 == 0 => 1,
		_ when YearsAgo % 10 == 0 => 2,
		_ when YearsAgo % 5 == 0 => 3,
		_ => 4
	};

	/// <summary>Loads articles by slug with their covers, leaving out any whose cover does not resolve.</summary>
	/// <param name="Context">The round's database context.</param>
	/// <param name="Articles">The edition's current articles.</param>
	/// <param name="Culture">The edition's content culture.</param>
	/// <param name="Slugs">The wanted slugs; repeats are fine.</param>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>The articles by slug.</returns>
	private static async Task<Dictionary<string, HomeIssue>> LoadIssuesAsync(
		WikiWikiWorldDbContext Context, IQueryable<ArticleRevision> Articles, string Culture, HashSet<string> Slugs, CancellationToken CancellationToken)
	{
		var Rows = await Articles
			.Where(x => Slugs.Contains(x.UrlSlug))
			.Select(x => new { x.UrlSlug, x.Title, x.Text })
			.ToListAsync(CancellationToken);
		Dictionary<string, string> CoverSlugs = [];
		foreach (var Row in Rows)
		{
			if (ArticleCoverReference.Extract(Row.Text) is { Length: > 0 } CoverSlug)
			{
				CoverSlugs[Row.UrlSlug] = SlugHelper.NormalizeReference(CoverSlug);
			}
		}

		Dictionary<string, CoverImage> Covers = await CoverImageLookup.LoadAsync(
			Context, MagazediaIdentity.SiteId, Culture, [.. CoverSlugs.Values.Distinct()], CancellationToken);
		Dictionary<string, HomeIssue> Issues = [];
		foreach (var Row in Rows)
		{
			if (CoverSlugs.TryGetValue(Row.UrlSlug, out string? CoverSlug) && Covers.TryGetValue(CoverSlug, out CoverImage? Cover))
			{
				Issues[Row.UrlSlug] = new(Row.Title, Row.UrlSlug, Cover);
			}
		}

		return Issues;
	}

	/// <summary>Loads the chosen Talk topics that are still public, in their chosen order.</summary>
	/// <param name="Context">The round's database context.</param>
	/// <param name="Articles">The edition's current articles.</param>
	/// <param name="Edition">The edition's hand-picked lists.</param>
	/// <param name="CancellationToken">Signals that the application is stopping.</param>
	/// <returns>The topics; deleted and VIP-only ones are left out.</returns>
	private static async Task<List<Topic>> LoadTopicsAsync(
		WikiWikiWorldDbContext Context, IQueryable<ArticleRevision> Articles, HomeEditionOptions Edition, CancellationToken CancellationToken)
	{
		List<Topic> Topics = [];
		foreach (HomeConversationOptions Pick in Edition.Conversations)
		{
			var Subject = await Context.ArticleTalkSubjects
				.AsNoTracking()
				.Where(x => x.Id == Pick.SubjectId && x.SiteId == MagazediaIdentity.SiteId && x.DateDeleted == null && x.DateRestricted == null)
				.Select(x => new
				{
					x.UrlSlug,
					ArticleSlug = Articles.Where(a => a.CanonicalArticleId == x.CanonicalArticleId).Select(a => a.UrlSlug).FirstOrDefault(),
					StartedBy = Context.Users.Where(u => u.Id == x.CreatedByUserId).Select(u => u.UserName).FirstOrDefault(),
					PostCount = x.ArticleTalkSubjectPosts.Count(p => p.DateDeleted == null),
					ReplyAuthor = x.ArticleTalkSubjectPosts
						.Where(p => p.Id == Pick.ReplyPostId && p.DateDeleted == null)
						.Select(p => Context.Users.Where(u => u.Id == p.CreatedByUserId).Select(u => u.UserName).FirstOrDefault())
						.FirstOrDefault()
				})
				.FirstOrDefaultAsync(CancellationToken);
			if (Subject is { ArticleSlug: string ArticleSlug, PostCount: > 0 })
			{
				Topics.Add(new(ArticleSlug, $"/{ArticleSlug}/talk/{Subject.UrlSlug}", Pick.Quote, Subject.StartedBy, Subject.PostCount - 1,
					Subject.ReplyAuthor, Subject.ReplyAuthor is null ? null : Pick.ReplyQuote));
			}
		}

		return Topics;
	}

	/// <summary>An article's slug and title.</summary>
	/// <param name="UrlSlug">The URL slug.</param>
	/// <param name="Title">The title.</param>
	internal sealed record ArticleName(string UrlSlug, string Title)
	{
		/// <summary>Gets the title's first part, the publication's name.</summary>
		public string Publication => Title.Split(" - ")[0];
	}

	/// <summary>A dated issue that could stand for its year.</summary>
	/// <param name="Year">The year on the cover.</param>
	/// <param name="IsWholeMonth">Whether it is dated only to the month.</param>
	/// <param name="Name">The article.</param>
	/// <param name="DailyOrder">Its place in today's shuffle.</param>
	private sealed record AnniversaryCandidate(int Year, bool IsWholeMonth, ArticleName Name, int DailyOrder);

	/// <summary>A public Talk topic before its article's cover is known.</summary>
	/// <param name="ArticleSlug">The article it is about.</param>
	/// <param name="Url">The topic's address.</param>
	/// <param name="Quote">The chosen words.</param>
	/// <param name="StartedBy">Who started it.</param>
	/// <param name="ReplyCount">The posts after the first.</param>
	/// <param name="ReplyAuthor">Who wrote the quoted reply.</param>
	/// <param name="ReplyQuote">The reply's chosen words.</param>
	private sealed record Topic(string ArticleSlug, string Url, string Quote, string? StartedBy, int ReplyCount, string? ReplyAuthor, string? ReplyQuote)
	{
		/// <summary>Completes the topic with its article.</summary>
		/// <param name="Issue">The article and its cover.</param>
		/// <returns>The topic as the home page shows it.</returns>
		public HomeConversation Build(HomeIssue Issue) => new(Issue, Url, Quote, StartedBy, ReplyCount, ReplyAuthor, ReplyQuote);
	}
}
