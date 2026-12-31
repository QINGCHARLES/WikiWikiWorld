using System.Text;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Searches current article revisions for the header typeahead and the full <c>/Search</c> page. Title matches are
/// ranked exact, prefix, numbered issue, word start, substring, then titles with every word of the query in any order
/// ("playboy 2026" finds "Playboy (USA) - Fall 2026"). A publication name followed by a phrase in issue prose
/// ranks ahead of other body matches. Queries run through the
/// context's site, culture and soft-delete filters and leave out auto-created user pages (<see cref="ArticleType.User"/>).
/// </summary>
/// <remarks>
/// Matching uses SQLite <c>LIKE</c>, which is case-insensitive for ASCII letters only. User-typed <c>%</c>, <c>_</c>
/// and <c>\</c> are escaped so they match literally.
/// </remarks>
/// <param name="Context">The database context for the current request.</param>
public sealed partial class ArticleSearchService(WikiWikiWorldDbContext Context)
{
	/// <summary>
	/// The most rows the typeahead shows.
	/// </summary>
	public const int MaxSuggestions = 8;

	/// <summary>
	/// The shortest trimmed query the typeahead answers.
	/// </summary>
	public const int MinSuggestionQueryLength = 2;

	/// <summary>
	/// The shortest query for which the typeahead also scans article bodies; two letters match nearly every body.
	/// </summary>
	private const int MinBodySuggestionQueryLength = 3;

	/// <summary>
	/// Queries are truncated to this many characters before matching.
	/// </summary>
	private const int MaxQueryLength = 100;

	/// <summary>
	/// The most words of a query matched separately; later words are ignored.
	/// </summary>
	private const int MaxQueryWords = 8;

	/// <summary>
	/// The escape character passed to every <c>LIKE</c> pattern.
	/// </summary>
	private const string LikeEscape = "\\";

	/// <summary>
	/// Returns up to <see cref="MaxSuggestions"/> ranked matches for the header typeahead: titles first, then (for
	/// queries of three or more characters) body matches whose visible prose contains the query.
	/// </summary>
	/// <param name="Query">The raw query typed by the reader.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The ranked suggestions; empty when the trimmed query is shorter than <see cref="MinSuggestionQueryLength"/>.</returns>
	public async Task<IReadOnlyList<ArticleSearchResult>> SuggestAsync(string? Query, CancellationToken CancellationToken)
	{
		string Trimmed = NormalizeQuery(Query);
		if (Trimmed.Length < MinSuggestionQueryLength)
		{
			return [];
		}

		IQueryable<TitleCandidate> Candidates = QueryTitleCandidates(Trimmed);
		List<ArticleSearchResult> Results = await QueryTitlesAsync(Candidates, Trimmed, MaxSuggestions, CancellationToken);
		int RemainingSlots = MaxSuggestions - Results.Count;
		if (RemainingSlots == 0 || Trimmed.Length < MinBodySuggestionQueryLength)
		{
			return Results;
		}

		// Over-fetch because a body hit inside directive markup (a slug, a property) has no readable snippet and is dropped.
		List<BodyCandidate> BodyMatches = await QueryBodiesAsync(Candidates, Trimmed, RemainingSlots * 3, CancellationToken);
		foreach (BodyCandidate Candidate in BodyMatches)
		{
			string? Snippet = BuildSnippet(Candidate.Text, Candidate.Subject ?? Trimmed, LeadingChars: 24, TrailingChars: 90);
			if (Snippet is null)
			{
				continue;
			}

			Results.Add(new ArticleSearchResult(Candidate.Title, Candidate.UrlSlug, Candidate.Type, IsTitleMatch: false, Snippet));
			if (Results.Count == MaxSuggestions)
			{
				break;
			}
		}

		return Results;
	}

	/// <summary>
	/// Returns the ranked title matches followed by the body matches for the full search page, or one page of them.
	/// </summary>
	/// <param name="Query">The raw query submitted by the reader.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <param name="Skip">Matches to pass over from the start of the list.</param>
	/// <param name="Take">The most matches to return, or <see langword="null"/> for the rest.</param>
	/// <returns>The matches; body matches carry a plain-text snippet when the query appears in visible prose.</returns>
	public async Task<IReadOnlyList<ArticleSearchResult>> SearchAsync(string? Query, CancellationToken CancellationToken, int Skip = 0, int? Take = null)
	{
		string Trimmed = NormalizeQuery(Query);
		if (Trimmed.Length == 0)
		{
			return [];
		}

		IQueryable<TitleCandidate> Candidates = QueryTitleCandidates(Trimmed);
		List<ArticleSearchResult> Results = await QueryTitlesAsync(Candidates, Trimmed, Take, CancellationToken, Skip);
		if (Results.Count == Take)
		{
			return Results;
		}

		int BodySkip = Skip == 0 ? 0 : Math.Max(0, Skip - await WhereTitleMatches(Candidates).CountAsync(CancellationToken));
		List<BodyCandidate> BodyMatches = await QueryBodiesAsync(Candidates, Trimmed, Take - Results.Count, CancellationToken, BodySkip);
		foreach (BodyCandidate Candidate in BodyMatches)
		{
			string? Snippet = BuildSnippet(Candidate.Text, Candidate.Subject ?? Trimmed, LeadingChars: 80, TrailingChars: 80);
			Results.Add(new ArticleSearchResult(Candidate.Title, Candidate.UrlSlug, Candidate.Type, IsTitleMatch: false, Snippet));
		}

		return Results;
	}

	/// <summary>
	/// Counts everything <see cref="SearchAsync"/> can return for a query.
	/// </summary>
	/// <param name="Query">The raw query submitted by the reader.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <returns>The number of title and body matches together.</returns>
	public async Task<int> CountAsync(string? Query, CancellationToken CancellationToken)
	{
		string Trimmed = NormalizeQuery(Query);
		if (Trimmed.Length == 0)
		{
			return 0;
		}

		IQueryable<TitleCandidate> Candidates = QueryTitleCandidates(Trimmed);
		List<BodyCandidate> Issues = await FindIssueMatchesAsync(Candidates, Trimmed, CancellationToken);
		return await WhereTitleMatches(Candidates).CountAsync(CancellationToken)
			+ Issues.Count + await WhereBodyMatches(Candidates, Trimmed, Issues).CountAsync(CancellationToken);
	}

	/// <summary>
	/// Searches only the given articles, in memory. Titles match as everywhere else but bodies more strictly: the query
	/// must start a word of the visible prose, so the list is not padded with accidental or citation-only matches.
	/// </summary>
	/// <param name="Query">The raw query typed by the reader.</param>
	/// <param name="Articles">The articles to search.</param>
	/// <returns>Exact numbered issues first, then other title matches, then prose matches. Cover date breaks ties.</returns>
	public static IReadOnlyList<DownloadSearchResult> SearchDownloads(string? Query, IEnumerable<DownloadableArticle> Articles)
	{
		string Trimmed = NormalizeQuery(Query);
		if (Trimmed.Length < MinSuggestionQueryLength)
		{
			return [];
		}

		string Lookup = FoldDigits(Trimmed);
		string[] Words = SplitWords(Lookup);
		Match Issue = IssueQueryRegex().Match(Lookup);
		List<DownloadSearchResult> ExactIssues = [];
		List<DownloadSearchResult> Titles = [];
		List<DownloadSearchResult> Bodies = [];
		IReadOnlyCollection<DownloadableArticle> Available = Articles as IReadOnlyCollection<DownloadableArticle> ?? [.. Articles];
		(string Name, string Subject)? Shorthand = null;
		if (CanShorten(Trimmed))
		{
			string Start = PublicationStart(Trimmed);
			Shorthand = ResolvePublication(Trimmed, Available
				.Where(a => a.Title.StartsWith(Start, StringComparison.OrdinalIgnoreCase))
				.Select(a => a.Title.Split(" - ", 2)[0]));
		}
		(string Sign, string Word, string Hash) = Issue.Success
			? IssueTitles(Issue.Groups["Publication"].Value, Issue.Groups["Number"].Value)
			: (string.Empty, string.Empty, string.Empty);
		bool UsesStoredIssuePrefix = Issue.Success && IsStoredDesignation(Lookup, Sign, Word, Hash);
		bool HasDigits = Lookup.Any(char.IsAsciiDigit);
		foreach (DownloadableArticle Article in Available)
		{
			string Title = HasDigits ? FoldDigits(Article.Title) : Article.Title;
			if (Issue.Success && (MatchesIssue(Title, Sign) || MatchesIssue(Title, Word) || MatchesIssue(Title, Hash)))
			{
				ExactIssues.Add(new(Article, null));
			}
			else if ((Title.Contains(Lookup, StringComparison.OrdinalIgnoreCase)
				&& (!UsesStoredIssuePrefix || !Title.StartsWith(Lookup, StringComparison.OrdinalIgnoreCase)))
				|| (Words.Length > 1 && Words.All(w => ContainsWord(Title, w))))
			{
				Titles.Add(new(Article, null));
			}
			else if (Trimmed.Length >= MinBodySuggestionQueryLength
				&& BuildProseSnippet(Article.Prose, IssueSubject(Article.Title, Trimmed, Shorthand) ?? Trimmed, LeadingChars: 24, TrailingChars: 90, AtWordStart: true) is { } Snippet)
			{
				Bodies.Add(new(Article, Snippet));
			}
		}

		return [.. NewestFirst(ExactIssues), .. NewestFirst(Titles), .. NewestFirst(Bodies).OrderByDescending(r =>
			IssueSubject(r.Article.Title, Trimmed, Shorthand) is { } Subject ? SubjectScore(r.Article.Prose, Subject) : 0)];

		static IEnumerable<DownloadSearchResult> NewestFirst(List<DownloadSearchResult> Results) => Results
			.OrderByDescending(r => r.Article.SortMonth)
			.ThenBy(r => r.Article.Title, StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>Detects a pasted issue title whose literal prefix could otherwise match a longer number.</summary>
	/// <param name="Query">The folded lookup text.</param>
	/// <param name="Sign">The numero sign form.</param>
	/// <param name="Word">The issue word form.</param>
	/// <param name="Hash">The issue word and hash form.</param>
	/// <returns>Whether the lookup uses a stored title format.</returns>
	private static bool IsStoredDesignation(string Query, string Sign, string Word, string Hash) =>
		Query.Equals(Sign, StringComparison.OrdinalIgnoreCase)
		|| Query.Equals(Word, StringComparison.OrdinalIgnoreCase)
		|| Query.Equals(Hash, StringComparison.OrdinalIgnoreCase);

	/// <summary>Requires the complete issue designation before any date or subtitle.</summary>
	/// <param name="Title">The indexed title.</param>
	/// <param name="Prefix">A publication and issue designation.</param>
	/// <returns>Whether the title ends or starts a new field at the boundary.</returns>
	private static bool MatchesIssue(string Title, string Prefix) =>
		Title.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
		&& (Title.Length == Prefix.Length || Title.AsSpan(Prefix.Length).StartsWith(" - ", StringComparison.Ordinal));

	/// <summary>Shares the numbered issue title forms between database and download searches.</summary>
	/// <param name="Publication">The publication name before pattern escaping.</param>
	/// <param name="Number">The issue number or range from the query.</param>
	/// <returns>The three stored designations without an optional date or subtitle.</returns>
	private static (string Sign, string Word, string Hash) IssueTitles(string Publication, string Number) =>
		($"{Publication} - № {Number}", $"{Publication} - Issue {Number}", $"{Publication} - Issue #{Number}");

	/// <summary>
	/// Checks a title for one word of a query by the rules of <see cref="QueryTitleCandidates"/>: text matches
	/// anywhere, a number only when complete.
	/// </summary>
	/// <param name="Title">The article title.</param>
	/// <param name="Word">The query word.</param>
	/// <returns>Whether the title contains the word.</returns>
	private static bool ContainsWord(string Title, string Word)
	{
		if (!NumberRegex().IsMatch(Word))
		{
			return Title.Contains(Word, StringComparison.OrdinalIgnoreCase);
		}

		bool IsYear = YearRegex().IsMatch(Word);
		for (int Index = Title.IndexOf(Word, StringComparison.Ordinal); Index >= 0; Index = Title.IndexOf(Word, Index + 1, StringComparison.Ordinal))
		{
			int End = Index + Word.Length;
			if ((Index == 0 || !ContinuesNumber(Title[Index - 1])) && (End == Title.Length || !ContinuesNumber(Title[End])))
			{
				return true;
			}
		}

		return false;

		bool ContinuesNumber(char c) => char.IsAsciiDigit(c) || (!IsYear && c is ('.' or '-'));
	}

	/// <summary>Maps keyboard variants to ASCII for comparison while keeping offsets into the printed text.</summary>
	/// <param name="Text">A query or a displayed title.</param>
	/// <returns>The original string when no full-width or Arabic-Indic digits occur.</returns>
	private static string FoldDigits(string Text) =>
		KeyboardDigitRegex().Replace(Text, m => char.GetNumericValue(m.ValueSpan[0]).ToString(System.Globalization.CultureInfo.InvariantCulture));

	/// <summary>Restricts digit equivalence to the same three additional sets used in SQLite patterns.</summary>
	/// <returns>A matcher for full-width and both Arabic-Indic digit sets.</returns>
	[GeneratedRegex("[٠-٩۰-۹０-９]", RegexOptions.CultureInvariant)]
	private static partial Regex KeyboardDigitRegex();

	/// <summary>Builds a SQLite GLOB literal with the same ASCII case handling as LIKE and equivalent digits.</summary>
	/// <param name="Text">A folded title prefix or numeric token, before adding wildcards.</param>
	/// <returns>A pattern in which user-supplied brackets and wildcards match literally.</returns>
	private static string TitleGlob(string Text)
	{
		StringBuilder Pattern = new();
		foreach (char c in Text)
		{
			if (char.IsAsciiDigit(c))
			{
				int Digit = c - '0';
				Pattern.Append('[').Append(c).Append((char)('٠' + Digit)).Append((char)('۰' + Digit)).Append((char)('０' + Digit)).Append(']');
			}
			else if (char.IsAsciiLetter(c))
			{
				Pattern.Append('[').Append(char.ToLowerInvariant(c)).Append(char.ToUpperInvariant(c)).Append(']');
			}
			else if (c is '[' or '*' or '?')
			{
				Pattern.Append('[').Append(c).Append(']');
			}
			else
			{
				Pattern.Append(c);
			}
		}
		return Pattern.ToString();
	}

	/// <summary>
	/// HTML-encodes text and wraps each case-insensitive occurrence of the query in <c>&lt;mark&gt;</c>. When the
	/// text does not contain the whole query, its separate words are marked instead.
	/// </summary>
	/// <param name="Text">The plain text to display.</param>
	/// <param name="Query">The reader's query; blank queries produce encoded text without marks.</param>
	/// <returns>Encoded HTML safe for <c>Html.Raw</c>.</returns>
	public static string Highlight(string? Text, string? Query)
	{
		string Trimmed = FoldDigits(NormalizeQuery(Query));
		if (Trimmed.Length == 0 || string.IsNullOrEmpty(Text))
		{
			return WebUtility.HtmlEncode(Text ?? string.Empty);
		}

		// Match before encoding so a numeric lookup cannot split an HTML character reference.
		string Comparable = FoldDigits(Text);
		string Pattern = Comparable.Contains(Trimmed, StringComparison.OrdinalIgnoreCase)
			? Regex.Escape(Trimmed)
			: string.Join('|', SplitWords(Trimmed).Where(w => w.Length > 1).OrderByDescending(w => w.Length).Select(Regex.Escape));
		if (Pattern.Length == 0)
		{
			return WebUtility.HtmlEncode(Text);
		}

		StringBuilder Result = new();
		int Start = 0;
		foreach (Match Hit in Regex.Matches(Comparable, Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			Result.Append(WebUtility.HtmlEncode(Text[Start..Hit.Index]));
			Result.Append("<mark>").Append(WebUtility.HtmlEncode(Text.Substring(Hit.Index, Hit.Length))).Append("</mark>");
			Start = Hit.Index + Hit.Length;
		}
		return Result.Append(WebUtility.HtmlEncode(Text[Start..])).ToString();
	}

	/// <summary>
	/// Trims the query and caps its length so a pasted paragraph cannot produce an unbounded pattern.
	/// </summary>
	/// <param name="Query">The raw query.</param>
	/// <returns>The trimmed, length-capped query; empty when blank.</returns>
	private static string NormalizeQuery(string? Query)
	{
		string Trimmed = Query?.Trim() ?? string.Empty;
		return Trimmed.Length > MaxQueryLength ? Trimmed[..MaxQueryLength].TrimEnd() : Trimmed;
	}

	/// <summary>
	/// Splits a query into its words, leaving out lone punctuation such as the dashes of a pasted title.
	/// </summary>
	/// <param name="Query">The normalized query.</param>
	/// <returns>At most <see cref="MaxQueryWords"/> words, without a leading <c>#</c>.</returns>
	private static string[] SplitWords(string Query) =>
		[.. Query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
			.Select(w => w.TrimStart('#'))
			.Where(w => w.Any(char.IsLetterOrDigit))
			.Take(MaxQueryWords)];

	/// <summary>
	/// Escapes <c>LIKE</c> metacharacters, including the escape character itself, so the query matches literally.
	/// </summary>
	/// <param name="Value">The text to embed in a pattern.</param>
	/// <returns>The escaped text, for use with <see cref="LikeEscape"/>.</returns>
	private static string EscapeLike(string Value) =>
		Value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

	/// <summary>
	/// Projects the title match flags used by both the title and body queries. The latter excludes title matches
	/// before applying its row limit, so a citation cannot give an issue a second result or take up a suggestion slot.
	/// </summary>
	/// <param name="Query">The normalized query.</param>
	/// <returns>A deferred query over the current, searchable article revisions.</returns>
	private IQueryable<TitleCandidate> QueryTitleCandidates(string Query)
	{
		string Escaped = EscapeLike(Query);
		string ContainsPattern = $"%{Escaped}%";
		string PrefixPattern = $"{Escaped}%";
		string Lookup = FoldDigits(Query);
		Match Issue = IssueQueryRegex().Match(Lookup);
		string? NumberSignPattern = null;
		string? IssueWordPattern = null;
		string? IssueHashPattern = null;
		bool UsesStoredIssuePrefix = false;
		if (Issue.Success)
		{
			string Publication = Issue.Groups["Publication"].Value;
			string Number = Issue.Groups["Number"].Value;
			(string NumberSignTitle, string IssueWordTitle, string IssueHashTitle) = IssueTitles(Publication, Number);
			NumberSignPattern = $"{TitleGlob(NumberSignTitle)} - *";
			IssueWordPattern = $"{TitleGlob(IssueWordTitle)} - *";
			IssueHashPattern = $"{TitleGlob(IssueHashTitle)} - *";
			UsesStoredIssuePrefix = IsStoredDesignation(Lookup, NumberSignTitle, IssueWordTitle, IssueHashTitle);
		}

		// Words match anywhere, but a number must be complete, so "cinefex 12" does not find № 127. A year may be one end
		// of a range ("Winter 2026-2027"); any other number may not, since № 127-128 is a different issue from № 127.
		string[] Words = SplitWords(Query);
		string? NumericLiteral = NumberRegex().IsMatch(Lookup) ? $"*{TitleGlob(Lookup)}*" : null;
		bool HasSeveralWords = Words.Length > 1;
		string[] TextPatterns = [.. Words.Where(w => !NumberRegex().IsMatch(FoldDigits(w))).Select(w => $"%{EscapeLike(w)}%")];
		string[] NumberPatterns = [.. Words.Select(FoldDigits).Where(w => NumberRegex().IsMatch(w)).Select(w =>
		{
			string Boundary = YearRegex().IsMatch(w) ? "[^0-9٠-٩۰-۹０-９]" : "[^0-9٠-٩۰-۹０-９.-]";
			return $"*{Boundary}{TitleGlob(w)}{Boundary}*";
		})];

		return Context.EditionArticles
			.AsNoTracking()
			.Where(R => R.IsCurrent && R.Type != ArticleType.User)
			.Select(R => new TitleCandidate
			{
				Revision = R,
				// A formatted issue query also goes through the whole-number check for article titles starting with it.
				IsLiteralMatch = NumericLiteral != null ? EF.Functions.Glob(R.Title, NumericLiteral)
					: EF.Functions.Like(R.Title, ContainsPattern, LikeEscape)
					&& (!UsesStoredIssuePrefix || R.Type != ArticleType.Article || !EF.Functions.Like(R.Title, PrefixPattern, LikeEscape)),
				// A title can end at the issue number. Appending a separator lets both forms require a complete number.
				IsIssueMatch = NumberSignPattern != null && R.Type == ArticleType.Article
					&& (EF.Functions.Glob(R.Title + " - ", NumberSignPattern!)
						|| EF.Functions.Glob(R.Title + " - ", IssueWordPattern!)
						|| EF.Functions.Glob(R.Title + " - ", IssueHashPattern!)),
				IsWordMatch = HasSeveralWords
					&& TextPatterns.All(P => EF.Functions.Like(R.Title, P, LikeEscape))
					&& NumberPatterns.All(P => EF.Functions.Glob(" " + R.Title + " ", P))
			});
	}

	/// <summary>
	/// Keeps the candidates whose title matches in any way.
	/// </summary>
	/// <param name="Candidates">The current revisions with their title match flags.</param>
	/// <returns>The title matches, unordered.</returns>
	private static IQueryable<TitleCandidate> WhereTitleMatches(IQueryable<TitleCandidate> Candidates) =>
		Candidates.Where(Candidate => Candidate.IsLiteralMatch || Candidate.IsIssueMatch || Candidate.IsWordMatch);

	/// <summary>
	/// Finds the subject following a publication name in a query such as "The Face Daft Punk".
	/// Readers may omit parentheses around a trailing edition, but must supply its full name.
	/// A date beside the subject must match the issue designation. Explicit issue numbers remain title searches.
	/// </summary>
	/// <param name="Title">The candidate issue title.</param>
	/// <param name="Query">The normalized search text.</param>
	/// <param name="Shorthand">An optional unambiguous name and the remaining subject from the reader.</param>
	/// <returns>The phrase to find in prose, or null when the publication does not match.</returns>
	private static string? IssueSubject(string Title, string Query, (string Name, string Subject)? Shorthand = null)
	{
		int Separator = Title.IndexOf(" - ", StringComparison.Ordinal);
		if (Separator <= 0 || IsNumberLookup(Query)) return null;

		if (Shorthand is { } Alias && Title.AsSpan(0, Separator).Equals(Alias.Name, StringComparison.OrdinalIgnoreCase))
			return SubjectForIssue(Title, Alias.Subject);

		string Publication = WithoutDoubleQuotes(Title[..Separator]);
		int Edition = Publication.EndsWith(')') ? Publication.LastIndexOf(" (", StringComparison.Ordinal) : -1;
		string? Unwrapped = Edition > 0 ? Publication[..(Edition + 1)] + Publication[(Edition + 2)..^1] : null;
		foreach (int End in PublicationEnds(Query))
		{
			string Prefix = WithoutDoubleQuotes(Query[..End]);
			if (Prefix.Length > 0 && (MatchesPublication(Publication, Prefix)
				|| (Unwrapped is not null && MatchesPublication(Unwrapped, Prefix))))
			{
				return SubjectForIssue(Title, Query[End..].TrimStart());
			}
		}

		return null;
	}

	/// <summary>Keeps numbered lookups out of prose search unless a bare final year can qualify a subject.</summary>
	/// <param name="Query">The trimmed reader query.</param>
	/// <returns>True for an explicit issue marker or a final number outside the year range.</returns>
	private static bool IsNumberLookup(string Query)
	{
		string Lookup = FoldDigits(Query);
		Match Issue = IssueQueryRegex().Match(Lookup);
		return Issue.Success && (Issue.Groups["Marker"].Success || !YearRegex().IsMatch(Issue.Groups["Number"].Value));
	}

	/// <summary>Separates an optional date at either end of a subject from the phrase to find in prose.</summary>
	/// <param name="Title">The stored issue title, including its publication and designation.</param>
	/// <param name="Subject">The words after the matched publication name.</param>
	/// <returns>The prose phrase, or null for a different cover date or a date without a subject.</returns>
	private static string? SubjectForIssue(string Title, string Subject)
	{
		Match Date = SubjectDateRegex().Match(Subject);
		if (!Date.Success) return Subject;

		string Designation = Title[(Title.LastIndexOf(" - ", StringComparison.Ordinal) + 3)..];
		string Requested = Date.Groups["Date"].Value;
		if (!Designation.Equals(Requested, StringComparison.OrdinalIgnoreCase)
			&& (!Designation.EndsWith(" " + Requested, StringComparison.OrdinalIgnoreCase)
				|| !DatedDesignationRegex().IsMatch(Designation)))
		{
			return null;
		}

		string Phrase = Subject.Remove(Date.Index, Date.Length).Trim();
		return Phrase.Any(char.IsLetter) ? Phrase : null;
	}

	/// <summary>Matches a whole publication name, allowing the reader to omit a leading definite article.</summary>
	/// <param name="Publication">The candidate title before its issue designation.</param>
	/// <param name="Prefix">The portion of the query preceding the proposed subject.</param>
	/// <returns>True only for an exact name match with or without a leading The.</returns>
	private static bool MatchesPublication(string Publication, string Prefix) =>
		Publication.Equals(Prefix, StringComparison.OrdinalIgnoreCase)
		|| (Publication.StartsWith("The ", StringComparison.OrdinalIgnoreCase)
			&& Publication.AsSpan(4).Equals(Prefix, StringComparison.OrdinalIgnoreCase));

	/// <summary>Ignores double quotes in magazine names while keeping the subject's original spelling.</summary>
	/// <param name="Name">The publication part of a query or title.</param>
	/// <returns>The name with straight and typographic double quotes removed.</returns>
	private static string WithoutDoubleQuotes(string Name) =>
		Name.Replace("\"", "").Replace("“", "").Replace("”", "");

	/// <summary>Shares publication boundaries between the SQLite filter and the visible prose check.</summary>
	/// <param name="Query">The normalized search text.</param>
	/// <returns>Bounded word breaks followed by a subject containing a letter, excluding a date alone.</returns>
	private static IEnumerable<int> PublicationEnds(string Query) =>
		Enumerable.Range(1, Query.Length - 1)
			.Where(i => char.IsWhiteSpace(Query[i]) && Query[(i + 1)..].Any(char.IsLetter))
			.Take(MaxQueryWords)
			.Where(i => !char.IsAsciiDigit(Query[^1]) || SubjectDateRegex().Match(Query[(i + 1)..]).Length != Query.Length - i - 1);

	/// <summary>Matches typographic single quotes and apostrophes without shifting snippet offsets.</summary>
	/// <param name="Text">A phrase or the visible prose being searched.</param>
	/// <returns>Text with each curly single quote replaced by a straight one.</returns>
	private static string FoldSingleQuotes(string Text) => Text.Replace('‘', '\'').Replace('’', '\'');

	/// <summary>Ranks repeated whole mentions ahead of incidental substrings while preserving prefix searches.</summary>
	/// <param name="Prose">Visible text without directive metadata.</param>
	/// <param name="Subject">The search phrase after the publication name.</param>
	/// <returns>Zero for no match, one for a substring, then one additional point per whole phrase.</returns>
	private static int SubjectScore(string Prose, string Subject)
	{
		Subject = FoldSingleQuotes(Subject);
		if (Subject.Contains('\''))
		{
			Prose = FoldSingleQuotes(Prose);
		}
		int Index = Prose.IndexOf(Subject, StringComparison.OrdinalIgnoreCase);
		if (Index < 0) return 0;
		int Score = 1;
		while (Index >= 0)
		{
			int End = Index + Subject.Length;
			if ((Index == 0 || !char.IsLetterOrDigit(Prose[Index - 1])) && (End == Prose.Length || !char.IsLetterOrDigit(Prose[End])))
			{
				Score++;
			}
			Index = Prose.IndexOf(Subject, End, StringComparison.OrdinalIgnoreCase);
		}
		return Score;
	}

	/// <summary>Restricts shorthand lookup to a multiword name followed by a nonnumeric subject.</summary>
	/// <param name="Query">The normalized reader query.</param>
	/// <returns>Whether two publication words and a subject are possible.</returns>
	private static bool CanShorten(string Query) =>
		char.IsLetterOrDigit(Query[0]) && !IsNumberLookup(Query) && PublicationEnds(Query).Skip(1).Any();

	/// <summary>Limits title lookup to the first word, stopping before a possessive that may follow an omitted exclamation point.</summary>
	/// <param name="Query">A query eligible for publication shorthand.</param>
	/// <returns>The literal start shared by the candidate names.</returns>
	private static string PublicationStart(string Query) => Query.Split([' ', '\'', '’'], 2)[0];

	/// <summary>
	/// Expands only unambiguous multiword names. A literal publication takes precedence over a
	/// subtitle or punctuation variant. The subject is copied from the original query.
	/// </summary>
	/// <param name="Query">The normalized reader query.</param>
	/// <param name="Names">Publication names in the current search scope.</param>
	/// <returns>The complete publication and remaining subject, or null when the name is exact, ambiguous or unknown.</returns>
	private static (string Name, string Subject)? ResolvePublication(string Query, IEnumerable<string> Names)
	{
		HashSet<string> Publications = Names.ToHashSet(StringComparer.OrdinalIgnoreCase);
		foreach (int End in PublicationEnds(Query).Skip(1).Reverse())
		{
			string Prefix = Query[..End];
			if (Publications.Contains(Prefix)) return null;
			string? Match = null;
			foreach (string Name in Publications)
			{
				int Colon = Name.IndexOf(": ", StringComparison.Ordinal);
				string Short = Colon > 0 && !Name.Contains('(') ? Name[..Colon] : Name;
				Short = Short.Replace('-', ' ').Replace(" & ", " and ").Replace("!'s", "'s", StringComparison.OrdinalIgnoreCase);
				if (!Short.Equals(Prefix, StringComparison.OrdinalIgnoreCase)) continue;
				if (Match is not null) return null;
				Match = Name;
			}
			if (Match is not null) return (Match, Query[End..].TrimStart());
		}
		return null;
	}

	/// <summary>
	/// SQLite ignores parentheses in the title prefilter. IssueSubject then checks the full publication
	/// and edition before extracting prose. Resolve visible matches before counting or
	/// paging so a phrase in a citation, image filename or other hidden field cannot consume a result slot.
	/// </summary>
	/// <param name="Query">The normalized search text.</param>
	/// <param name="CancellationToken">Cancels the database read.</param>
	/// <param name="Candidates">Current searchable revisions with title match flags.</param>
	/// <returns>Issues with matching prose in relevance order, excluding title matches.</returns>
	private static async Task<List<BodyCandidate>> FindIssueMatchesAsync(IQueryable<TitleCandidate> Candidates, string Query, CancellationToken CancellationToken)
	{
		if (IsNumberLookup(Query)) return [];

		string[] Prefixes = [.. PublicationEnds(Query)
			.Select(i => WithoutDoubleQuotes(Query[..i]).Replace("(", "").Replace(")", ""))
			.Where(p => p.Length > 0)
			.SelectMany(p => new[] { EscapeLike(p) + " - %", "The " + EscapeLike(p) + " - %" })];
		if (Prefixes.Length == 0) return [];

		string FirstWord = EscapeLike(WithoutDoubleQuotes(Query.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries)[0])) + "%";
		List<(int Score, BodyCandidate Article)> Matches = [];
		IQueryable<ArticleRevision> Eligible = Candidates
			.Where(c => !c.IsLiteralMatch && !c.IsIssueMatch && !c.IsWordMatch)
			.Select(c => c.Revision)
			.Where(r => r.Type == ArticleType.Article);
		// A trailing year must appear in the title. Leave other years alone, including those in publication names.
		if (Query.Length > 4 && char.IsWhiteSpace(Query[^5]) && YearRegex().IsMatch(Query[^4..]))
		{
			string Year = Query[^4..];
			Eligible = Eligible.Where(r => r.Title.EndsWith(Year));
		}
		IQueryable<BodyCandidate> Rows = Eligible
			.Where(r => (EF.Functions.Like(r.Title, FirstWord, LikeEscape) || EF.Functions.Like(r.Title, "The " + FirstWord, LikeEscape)
					|| r.Title.Contains("\"") || r.Title.Contains("“") || r.Title.Contains("”"))
				&& Prefixes.Any(p => EF.Functions.Like(r.Title.Replace("\"", "").Replace("“", "").Replace("”", "").Replace("(", "").Replace(")", ""), p, LikeEscape)))
			.Select(r => new BodyCandidate(r.Title, r.UrlSlug, r.Type, r.Text));
		await foreach (BodyCandidate Row in Rows.AsAsyncEnumerable().WithCancellation(CancellationToken))
		{
			if (IssueSubject(Row.Title, Query) is not { } Subject) continue;
			int Score = SubjectScore(ToPlainProse(Row.Text), Subject);
			if (Score > 0) Matches.Add((Score, Row with { Subject = Subject }));
		}
		if (Matches.Count == 0 && CanShorten(Query))
		{
			// Read only titles sharing the opening word. A possessive can follow an omitted exclamation point.
			string Start = EscapeLike(PublicationStart(Query)) + "%";
			List<string> Names = await Candidates.Select(c => c.Revision)
				.Where(r => r.Type == ArticleType.Article && EF.Functions.Like(r.Title, Start, LikeEscape))
				.Select(r => r.Title.Contains(" - ") ? r.Title.Substring(0, r.Title.IndexOf(" - ")) : r.Title)
				.Distinct()
				.ToListAsync(CancellationToken);
			if (ResolvePublication(Query, Names) is { } Alias)
			{
				string Pattern = EscapeLike(Alias.Name) + " - %";
				IQueryable<BodyCandidate> Issues = Eligible
					.Where(r => EF.Functions.Like(r.Title, Pattern, LikeEscape))
					.Select(r => new BodyCandidate(r.Title, r.UrlSlug, r.Type, r.Text));
				await foreach (BodyCandidate Row in Issues.AsAsyncEnumerable().WithCancellation(CancellationToken))
				{
					if (SubjectForIssue(Row.Title, Alias.Subject) is not { } Subject) continue;
					int Score = SubjectScore(ToPlainProse(Row.Text), Subject);
					if (Score > 0) Matches.Add((Score, Row with { Subject = Subject }));
				}
			}
		}
		return [.. Matches.OrderByDescending(m => m.Score).ThenBy(m => m.Article.Title.Length)
			.ThenBy(m => m.Article.Title, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Article.UrlSlug, StringComparer.Ordinal)
			.Select(m => m.Article)];
	}

	/// <summary>
	/// Keeps phrase matches that did not already match by title or issue subject.
	/// </summary>
	/// <param name="Candidates">The current revisions with their title match flags.</param>
	/// <param name="Query">The normalized query.</param>
	/// <param name="Issues">The issue revisions with matching prose.</param>
	/// <returns>The body matches, unordered.</returns>
	private static IQueryable<ArticleRevision> WhereBodyMatches(IQueryable<TitleCandidate> Candidates, string Query, List<BodyCandidate> Issues)
	{
		string[] Slugs = [.. Issues.Select(i => i.UrlSlug)];
		string ContainsPattern = $"%{EscapeLike(Query)}%";
		return Candidates
			.Where(Candidate => !Candidate.IsLiteralMatch && !Candidate.IsIssueMatch && !Candidate.IsWordMatch)
			.Select(Candidate => Candidate.Revision)
			.Where(R => R.Type != ArticleType.Redirect && EF.Functions.Like(R.Text, ContainsPattern, LikeEscape) && !Slugs.Contains(R.UrlSlug));
	}

	/// <summary>
	/// Loads ranked title matches without reading article bodies. Within a rank, articles precede redirects,
	/// categories, files and info pages. Shorter titles come first within each type, with case-insensitive title ordering.
	/// </summary>
	/// <param name="Candidates">The current revisions with their title match flags.</param>
	/// <param name="Query">The normalized query.</param>
	/// <param name="Limit">The maximum rows, or <see langword="null"/> for all.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <param name="Skip">Matches to pass over first.</param>
	/// <returns>The ranked title matches.</returns>
	private async Task<List<ArticleSearchResult>> QueryTitlesAsync(IQueryable<TitleCandidate> Candidates, string Query, int? Limit, CancellationToken CancellationToken, int Skip = 0)
	{
		string Escaped = EscapeLike(Query);
		string PrefixPattern = $"{Escaped}%";
		string WordStartPattern = $"% {Escaped}%";
		string BracketedWordStartPattern = $"%({Escaped}%";
		string LowerQuery = Query.ToLowerInvariant();

		IQueryable<ArticleRevision> Matches = WhereTitleMatches(Candidates)
			.OrderBy(Candidate => Candidate.Revision.Title.ToLower() == LowerQuery ? 0
				: EF.Functions.Like(Candidate.Revision.Title, PrefixPattern, LikeEscape) ? 1
				: Candidate.IsIssueMatch ? 2
				: EF.Functions.Like(Candidate.Revision.Title, WordStartPattern, LikeEscape)
					|| EF.Functions.Like(Candidate.Revision.Title, BracketedWordStartPattern, LikeEscape) ? 3
				: Candidate.IsLiteralMatch ? 4
				: 5)
			.ThenBy(Candidate => Candidate.Revision.Type == ArticleType.Article ? 0
				: Candidate.Revision.Type == ArticleType.Redirect ? 1
				: Candidate.Revision.Type == ArticleType.Category ? 2
				: Candidate.Revision.Type == ArticleType.File ? 3
				: 4)
			.ThenBy(Candidate => Candidate.Revision.Title.Length)
			.ThenBy(Candidate => EF.Functions.Collate(Candidate.Revision.Title, "NOCASE"))
			.ThenBy(Candidate => Candidate.Revision.Id)
			.Select(Candidate => Candidate.Revision);

		if (Skip > 0)
		{
			Matches = Matches.Skip(Skip);
		}

		if (Limit is int Count)
		{
			Matches = Matches.Take(Count);
		}

		return await Matches
			.Select(R => new ArticleSearchResult(R.Title, R.UrlSlug, R.Type, true, null))
			.ToListAsync(CancellationToken);
	}

	/// <summary>
	/// Loads body matches that did not match by title, prioritizing publication subjects before type, title length and title.
	/// </summary>
	/// <param name="Candidates">The current revisions with their title match flags.</param>
	/// <param name="Query">The normalized query.</param>
	/// <param name="Limit">The maximum rows, or <see langword="null"/> for all.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	/// <param name="Skip">Matches to pass over first.</param>
	/// <returns>The candidates with their source text, for snippet extraction.</returns>
	private async Task<List<BodyCandidate>> QueryBodiesAsync(IQueryable<TitleCandidate> Candidates, string Query, int? Limit, CancellationToken CancellationToken, int Skip = 0)
	{
		List<BodyCandidate> Issues = await FindIssueMatchesAsync(Candidates, Query, CancellationToken);
		List<BodyCandidate> Results = [.. Issues.Skip(Skip).Take(Limit ?? Issues.Count)];
		if (Results.Count == Limit) return Results;
		Skip = Math.Max(0, Skip - Issues.Count);
		Limit -= Results.Count;
		IQueryable<ArticleRevision> Matches = WhereBodyMatches(Candidates, Query, Issues)
			.OrderBy(R => R.Type == ArticleType.Article ? 0 : R.Type == ArticleType.Category ? 1 : R.Type == ArticleType.File ? 2 : 3)
			.ThenBy(R => R.Title.Length)
			.ThenBy(R => EF.Functions.Collate(R.Title, "NOCASE"))
			.ThenBy(R => R.Id);

		if (Skip > 0)
		{
			Matches = Matches.Skip(Skip);
		}

		if (Limit is int Count)
		{
			Matches = Matches.Take(Count);
		}

		Results.AddRange(await Matches
			.Select(R => new BodyCandidate(R.Title, R.UrlSlug, R.Type, R.Text))
			.ToListAsync(CancellationToken));
		return Results;
	}

	/// <summary>
	/// Converts wiki source to readable prose and cuts a window around the first occurrence of the query.
	/// </summary>
	/// <param name="Text">The article's wiki source.</param>
	/// <param name="Query">The normalized query.</param>
	/// <param name="LeadingChars">Characters of context kept before the match.</param>
	/// <param name="TrailingChars">Characters of context kept after the match.</param>
	/// <returns>The snippet with ellipses at cut edges, or <see langword="null"/> when the query only occurs in markup.</returns>
	private static string? BuildSnippet(string Text, string Query, int LeadingChars, int TrailingChars) =>
		BuildProseSnippet(ToPlainProse(Text), Query, LeadingChars, TrailingChars, AtWordStart: false);

	/// <summary>
	/// Cuts a window around the first occurrence of the query in readable prose.
	/// </summary>
	/// <param name="Prose">The text from <see cref="ToPlainProse"/>.</param>
	/// <param name="Query">The normalized query.</param>
	/// <param name="LeadingChars">Characters of context kept before the match.</param>
	/// <param name="TrailingChars">Characters of context kept after the match.</param>
	/// <param name="AtWordStart">Whether the match must start a word, so "edge" does not match "knowledge".</param>
	/// <returns>The snippet with ellipses at cut edges, or <see langword="null"/> without a match.</returns>
	private static string? BuildProseSnippet(string Prose, string Query, int LeadingChars, int TrailingChars, bool AtWordStart)
	{
		Query = FoldSingleQuotes(Query);
		string SearchText = Query.Contains('\'') ? FoldSingleQuotes(Prose) : Prose;
		int Index = SearchText.IndexOf(Query, StringComparison.OrdinalIgnoreCase);
		while (AtWordStart && Index > 0 && char.IsLetterOrDigit(Prose[Index - 1]))
		{
			Index = SearchText.IndexOf(Query, Index + 1, StringComparison.OrdinalIgnoreCase);
		}

		if (Index < 0)
		{
			return null;
		}

		int Start = Math.Max(0, Index - LeadingChars);
		int End = Math.Min(Prose.Length, Index + Query.Length + TrailingChars);

		// Start and end on word boundaries where the window allows it.
		if (Start > 0)
		{
			int Space = Prose.IndexOf(' ', Start, Index - Start);
			if (Space >= 0)
			{
				Start = Space + 1;
			}
		}

		if (End < Prose.Length)
		{
			int Space = Prose.LastIndexOf(' ', End - 1, End - (Index + Query.Length));
			if (Space >= 0)
			{
				End = Space;
			}
		}

		string Snippet = Prose[Start..End].Trim();
		return $"{(Start > 0 ? "…" : string.Empty)}{Snippet}{(End < Prose.Length ? "…" : string.Empty)}";
	}

	/// <summary>
	/// Removes <c>{{…}}</c> directives (including nested and multi-line ones), Markdown link targets, emphasis,
	/// heading and quote markers, and collapses whitespace, leaving the prose a reader would see.
	/// </summary>
	/// <param name="Text">The article's wiki source.</param>
	/// <returns>Single-line plain prose.</returns>
	internal static string ToPlainProse(string Text)
	{
		StringBuilder Builder = new(Text.Length);
		int Depth = 0;
		for (int i = 0; i < Text.Length; i++)
		{
			if (i + 1 < Text.Length && Text[i] == '{' && Text[i + 1] == '{')
			{
				Depth++;
				i++;
			}
			else if (Depth > 0 && i + 1 < Text.Length && Text[i] == '}' && Text[i + 1] == '}')
			{
				Depth--;
				i++;
				Builder.Append(' ');
			}
			else if (Depth == 0)
			{
				Builder.Append(Text[i]);
			}
		}

		string Prose = MarkdownImageRegex().Replace(Builder.ToString(), " ");
		Prose = MarkdownLinkRegex().Replace(Prose, "$1");
		Prose = LineMarkerRegex().Replace(Prose, " ");
		Prose = EmphasisRegex().Replace(Prose, string.Empty).Replace('|', ' ');
		return WhitespaceRegex().Replace(Prose, " ").Trim();
	}

	/// <summary>
	/// Matches Markdown images, which carry no readable prose.
	/// </summary>
	[GeneratedRegex(@"!\[[^\]]*\]\([^)]*\)", RegexOptions.CultureInvariant)]
	private static partial Regex MarkdownImageRegex();

	/// <summary>
	/// Matches Markdown links, capturing the link text.
	/// </summary>
	[GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)", RegexOptions.CultureInvariant)]
	private static partial Regex MarkdownLinkRegex();

	/// <summary>
	/// Matches heading, quote and list markers at the start of a line, and whole horizontal-rule or table-rule lines.
	/// </summary>
	[GeneratedRegex(@"^[ \t]*(?:#{1,6}|>+|[-*+]|\d+\.)[ \t]+|^[ \t]*[-*_=|: ]{3,}[ \t\r]*$", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
	private static partial Regex LineMarkerRegex();

	/// <summary>
	/// Matches emphasis and code markers.
	/// </summary>
	[GeneratedRegex(@"\*{1,3}|_{2,3}|`+", RegexOptions.CultureInvariant)]
	private static partial Regex EmphasisRegex();

	/// <summary>
	/// Matches runs of whitespace, including line breaks.
	/// </summary>
	[GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
	private static partial Regex WhitespaceRegex();

	/// <summary>
	/// Captures a publication name followed by a running issue number, including the number's printed padding,
	/// decimal, or range. The title convention permits a separator and the reader can include an issue marker.
	/// </summary>
	[GeneratedRegex(@"^(?<Publication>.+?)\s+(?:-\s+)?(?<Marker>№\s*|No\.?\s+|#\s*|Issue\s+#?\s*)?(?<Number>[0-9]+(?:\.[0-9]+)?(?:-[0-9]+(?:\.[0-9]+)?)?)$",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex IssueQueryRegex();

	/// <summary>
	/// Matches a query word that is a number, including a decimal or a range such as 12-13.
	/// </summary>
	[GeneratedRegex(@"^[0-9]+(?:[.-][0-9]+)*$", RegexOptions.CultureInvariant)]
	private static partial Regex NumberRegex();

	private const string DateNames = "January|February|March|April|May|June|July|August|September|October|November|December|Spring|Summer|Fall|Autumn|Winter";

	/// <summary>Identifies a dated title field without treating a four-digit issue number as a year.</summary>
	/// <returns>A matcher for named months and seasons before the final year.</returns>
	[GeneratedRegex(@"\b(?:" + DateNames + ") [0-9]{4}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex DatedDesignationRegex();

	private const string SubjectDate = @"(?<Date>(?:(?:" + DateNames + ") )?(?:1[6-9]|20)[0-9]{2})";

	/// <summary>Recognises an English month or season with a year or bare year next to a publication subject.</summary>
	/// <returns>A matcher anchored to word boundaries at the start or end of the subject.</returns>
	[GeneratedRegex("^" + SubjectDate + @"(?:\s|$)|\s" + SubjectDate + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex SubjectDateRegex();

	/// <summary>
	/// Matches a query word that reads as a year.
	/// </summary>
	[GeneratedRegex(@"^(?:1[6-9]|20)[0-9]{2}$", RegexOptions.CultureInvariant)]
	private static partial Regex YearRegex();

	/// <summary>
	/// A current article revision and the title match flags used to rank it or omit it from body results.
	/// </summary>
	private sealed class TitleCandidate
	{
		/// <summary>
		/// Gets the revision behind the title and body queries.
		/// </summary>
		public required ArticleRevision Revision { get; init; }

		/// <summary>
		/// Gets whether the title contains the query as a continuous phrase.
		/// </summary>
		public bool IsLiteralMatch { get; init; }

		/// <summary>
		/// Gets whether the title identifies the requested publication and its complete issue number.
		/// </summary>
		public bool IsIssueMatch { get; init; }

		/// <summary>
		/// Gets whether the title contains every word of a query of several words, in any order.
		/// </summary>
		public bool IsWordMatch { get; init; }
	}

	/// <summary>
	/// A body match with the source text needed to build its snippet.
	/// </summary>
	/// <param name="Title">The article title.</param>
	/// <param name="UrlSlug">The article slug.</param>
	/// <param name="Type">The article type.</param>
	/// <param name="Text">The article's wiki source.</param>
	private sealed record BodyCandidate(string Title, string UrlSlug, ArticleType Type, string Text)
	{
		/// <summary>The matched phrase for issue snippets, excluding the publication name entered by the reader.</summary>
		public string? Subject { get; init; }
	}
}

/// <summary>
/// One search match.
/// </summary>
/// <param name="Title">The article title as matched.</param>
/// <param name="UrlSlug">The article slug, without any type prefix.</param>
/// <param name="Type">The article type, which decides the link path and badge.</param>
/// <param name="IsTitleMatch">Whether the query matched the title as a phrase or by issue number.</param>
/// <param name="Snippet">Plain-text context around a body match; <see langword="null"/> for title matches or when the query only occurs in markup.</param>
public sealed record ArticleSearchResult(string Title, string UrlSlug, ArticleType Type, bool IsTitleMatch, string? Snippet)
{
	/// <summary>
	/// Gets the canonical path for the article, including the <c>file:</c> prefix for file articles.
	/// </summary>
	public string Path => ArticleUrlHelper.BuildArticlePath(UrlSlug, Type);
}

/// <summary>A downloadable article that matched a search.</summary>
/// <param name="Article">The article and its files.</param>
/// <param name="Snippet">Plain-text context when only the body matched; <see langword="null"/> for a title match.</param>
public sealed record DownloadSearchResult(DownloadableArticle Article, string? Snippet);
