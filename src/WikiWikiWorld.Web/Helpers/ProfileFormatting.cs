namespace WikiWikiWorld.Web.Helpers;

/// <summary>
/// Small text formatters used by the profile pages.
/// </summary>
public static class ProfileFormatting
{
	/// <summary>
	/// Describes how long ago an instant was, such as <c>just over 2 hours ago</c>, reusing the site's
	/// <see cref="TimeAgo"/> wording without its "Updated" prefix. Instants in the future (clock skew) read as now.
	/// </summary>
	/// <param name="When">The past instant.</param>
	/// <param name="Now">The current instant.</param>
	/// <returns>A relative phrase in the current UI language; English is lower case.</returns>
	public static string ToRelativeTime(DateTimeOffset When, DateTimeOffset Now) =>
		TimeAgo.GetRelativeTime(Now, When > Now ? Now : When);
}
