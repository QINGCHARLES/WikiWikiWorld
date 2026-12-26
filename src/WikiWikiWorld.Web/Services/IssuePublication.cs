namespace WikiWikiWorld.Web.Services;

/// <summary>
/// The publication an issue article belongs to, as the save warnings need it.
/// </summary>
/// <param name="Title">The publication article's title, such as <c>Playboy (Argentina)</c>.</param>
/// <param name="DisplayTitle">The publication's display title, such as a logo token over the edition name, or
/// <see langword="null"/> when it has none.</param>
/// <param name="IssueNumbering">The publication's hidden <c>IssueNumbering</c> override, such as <c>Issue 01</c>, or
/// <see langword="null"/> when it has none.</param>
public sealed record class IssuePublication(string Title, string? DisplayTitle, string? IssueNumbering)
{
	/// <summary>Current publication source for checking the issue link across all its grids.</summary>
	public string Text { get; init; } = "";
}
