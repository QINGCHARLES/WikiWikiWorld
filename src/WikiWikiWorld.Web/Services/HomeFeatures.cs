namespace WikiWikiWorld.Web.Services;

/// <summary>An issue shown outside the home grid, with its cover.</summary>
/// <param name="Title">The article title, in the <c>Publication - Number - Date</c> convention.</param>
/// <param name="UrlSlug">The article's URL slug.</param>
/// <param name="Cover">The cover, or <see langword="null"/> when an "18+" tile stands in for it.</param>
public sealed record HomeIssue(string Title, string UrlSlug, CoverImage? Cover)
{
	private string[] Parts => Title.Split(" - ");

	/// <summary>Gets the publication's name, the title's first part.</summary>
	public string Publication => Parts[0];

	/// <summary>Gets everything after the publication, such as "№ 1, March 1980"; empty for a title of one part.</summary>
	public string Issue => string.Join(", ", Parts.Skip(1));

	/// <summary>Gets the title's last part, which is the cover date on a dated issue.</summary>
	public string LastPart => Parts[^1];
}

/// <summary>The issue the editors recommend this week.</summary>
/// <param name="Issue">The issue.</param>
/// <param name="Reason">Why it was picked.</param>
/// <param name="ReadSlug">The slug of the article to read about it.</param>
/// <param name="ReadLabel">The words of the link to that article.</param>
/// <param name="TitleHtml">Safe markup for the issue's title as its own article shows it, with the publication's logo if it has one.</param>
/// <param name="TitleFitStyle">The title's fit-to-width properties: those of <see cref="DisplayTitleHelper.BuildFitStyle"/>, plus <c>--title-line-chars</c>, the length of its longest line of text.</param>
public sealed record HomeEditorsPick(
	HomeIssue Issue, string Reason, string ReadSlug, string ReadLabel, string TitleHtml = "", string TitleFitStyle = "")
{
	/// <summary>Gets the companion collection when the publication still exists and a label was supplied.</summary>
	public (string Slug, string Label)? Run { get; init; }
}

/// <summary>An issue dated around today in an earlier year.</summary>
/// <param name="Year">The year on the cover.</param>
/// <param name="IsWholeMonth">Whether the issue is dated only to this month, not this week.</param>
/// <param name="Issue">The issue.</param>
public sealed record HomeAnniversary(int Year, bool IsWholeMonth, HomeIssue Issue);

/// <summary>A Talk topic chosen for the home page.</summary>
/// <param name="Issue">The article it is about.</param>
/// <param name="Url">The topic's site-relative address.</param>
/// <param name="Quote">The chosen words from the opening post.</param>
/// <param name="StartedBy">The member who started it, or <see langword="null"/> when the account is gone.</param>
/// <param name="ReplyCount">The visible posts after the opening one.</param>
/// <param name="ReplyAuthor">Who wrote the quoted reply, or <see langword="null"/> without one.</param>
/// <param name="ReplyQuote">The chosen words from the reply, or <see langword="null"/> without one.</param>
public sealed record HomeConversation(
	HomeIssue Issue, string Url, string Quote, string? StartedBy, int ReplyCount, string? ReplyAuthor, string? ReplyQuote);

/// <summary>A run of issues with one missing.</summary>
/// <param name="Before">The issues before the gap, oldest first; never empty.</param>
/// <param name="After">The issues after the gap, oldest first; never empty.</param>
/// <param name="MissingNumber">The missing issue's number.</param>
/// <param name="MissingDate">The missing issue's cover date.</param>
public sealed record HomeShelf(IReadOnlyList<HomeIssue> Before, IReadOnlyList<HomeIssue> After, string MissingNumber, string MissingDate);

/// <summary>Everything an edition's home page shows besides its grid, prepared in the background.</summary>
/// <param name="ChartYear">The year the charts cover.</param>
/// <param name="MostRead">The most read issues, in rank order.</param>
/// <param name="MostDownloaded">The most downloaded issues, in rank order.</param>
/// <param name="EditorsPick">This week's recommendation, or <see langword="null"/> without one.</param>
/// <param name="Anniversaries">Issues dated around today, oldest year first.</param>
/// <param name="FeaturedAnniversary">The index in <paramref name="Anniversaries"/> shown first.</param>
/// <param name="Conversations">The chosen Talk topics.</param>
/// <param name="Shelf">The shelf with a gap, or <see langword="null"/>.</param>
public sealed record HomeFeatures(
	int ChartYear,
	IReadOnlyList<HomeIssue> MostRead,
	IReadOnlyList<HomeIssue> MostDownloaded,
	HomeEditorsPick? EditorsPick,
	IReadOnlyList<HomeAnniversary> Anniversaries,
	int FeaturedAnniversary,
	IReadOnlyList<HomeConversation> Conversations,
	HomeShelf? Shelf);
