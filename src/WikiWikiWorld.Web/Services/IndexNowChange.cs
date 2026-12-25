using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// How soon a changed page is announced when the daily IndexNow limit leaves no room for everything.
/// </summary>
public enum IndexNowPriority
{
	/// <summary>A page still marked <c>{{Stub}}</c>, usually little more than a cover. It uses only part of the daily limit.</summary>
	Stub,

	/// <summary>A full article, a new download, or a page that moved, disappeared or came back. It goes first.</summary>
	Full
}

/// <summary>
/// A page to announce through IndexNow.
/// </summary>
/// <param name="Url">The page's absolute https URL.</param>
/// <param name="Priority">How soon it should be announced.</param>
public readonly record struct IndexNowPage(Uri Url, IndexNowPriority Priority);

/// <summary>
/// Decides whether an edit changes a page enough to be worth a search engine's visit.
/// </summary>
/// <remarks>
/// Bing stopped acting on the site's notices once most of them were for housekeeping such as navigation links and
/// categories. Those edits are no longer announced; crawlers still find them through the sitemap and their own visits.
/// </remarks>
public static class IndexNowChange
{
	/// <summary>The marker authors put on an incomplete article.</summary>
	private const string StubMarker = "{{Stub}}";

	/// <summary>The start of the directive that shows an issue's download.</summary>
	private const string DownloadsMarker = "{{DownloadsBox ";

	/// <summary>
	/// Ranks a page by whether its article is still a stub.
	/// </summary>
	/// <param name="Text">The article's current text.</param>
	/// <returns><see cref="IndexNowPriority.Stub"/> for a stub; otherwise <see cref="IndexNowPriority.Full"/>.</returns>
	public static IndexNowPriority RankPage(string Text) =>
		Text.Contains(StubMarker, StringComparison.Ordinal) ? IndexNowPriority.Stub : IndexNowPriority.Full;

	/// <summary>
	/// Ranks an edit that keeps the page's address, or rules it out as housekeeping.
	/// </summary>
	/// <param name="Before">The revision that was public.</param>
	/// <param name="After">The revision replacing it.</param>
	/// <param name="MinChangedWords">How many words must be added or removed for the edit to count.</param>
	/// <returns>The priority, or <see langword="null"/> when the edit is too small to announce.</returns>
	public static IndexNowPriority? RankEdit(ArticleRevision Before, ArticleRevision After, int MinChangedWords)
	{
		IndexNowPriority Priority = RankPage(After.Text);
		bool IsCompleted = Priority == IndexNowPriority.Full && RankPage(Before.Text) == IndexNowPriority.Stub;
		if (IsCompleted || AddsDownload(Before.Text, After.Text))
			return IndexNowPriority.Full;

		return CountChangedWords(Before.Text, After.Text) >= MinChangedWords ? Priority : null;
	}

	/// <summary>
	/// Tests whether an edit adds a download, or points an existing downloads box at a different file.
	/// </summary>
	/// <param name="Before">The text before the edit.</param>
	/// <param name="After">The text after the edit.</param>
	/// <returns><see langword="true"/> when a downloads line is new.</returns>
	private static bool AddsDownload(string Before, string After)
	{
		foreach (ReadOnlySpan<char> Line in After.AsSpan().EnumerateLines())
		{
			ReadOnlySpan<char> Directive = Line.Trim();
			if (Directive.StartsWith(DownloadsMarker, StringComparison.Ordinal) && !Before.AsSpan().Contains(Directive, StringComparison.Ordinal))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Counts the words an edit adds or removes, whichever is more. Moving text around counts as no change, and a
	/// rewritten passage counts once rather than as both a removal and an addition.
	/// </summary>
	/// <param name="Before">The text before the edit.</param>
	/// <param name="After">The text after the edit.</param>
	/// <returns>The number of whitespace-separated words changed.</returns>
	private static int CountChangedWords(string Before, string After)
	{
		Dictionary<string, int> Balance = new(StringComparer.Ordinal);
		foreach (string Word in Before.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
			Balance[Word] = Balance.GetValueOrDefault(Word) - 1;
		foreach (string Word in After.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
			Balance[Word] = Balance.GetValueOrDefault(Word) + 1;

		int AddedCount = Balance.Values.Where(Count => Count > 0).Sum();
		int RemovedCount = -Balance.Values.Where(Count => Count < 0).Sum();
		return Math.Max(AddedCount, RemovedCount);
	}
}
