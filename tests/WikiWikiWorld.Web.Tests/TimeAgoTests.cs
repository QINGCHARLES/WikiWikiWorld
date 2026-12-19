using System.Globalization;
using WikiWikiWorld.Web.Helpers;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Protects the distinct wording of article, revision history and discussion timestamps.</summary>
public sealed class TimeAgoTests
{
	/// <summary>Checks plural selection, small numbers and qualifier placement in the request's UI language.</summary>
	/// <param name="Language">Site language, independent of the server's formatting culture.</param>
	/// <param name="Minutes">Elapsed whole minutes at the time of rendering.</param>
	/// <param name="Relative">Expected article and profile wording.</param>
	/// <param name="History">Expected revision history wording.</param>
	/// <param name="Discussion">Expected compact label for the same instant.</param>
	[Theory]
	[InlineData("en", 0, "less than a minute ago", "Updated less than a minute ago", "Just now")]
	[InlineData("en", 1, "one minute ago", "Updated one minute ago", "1 min ago")]
	[InlineData("en", 9, "nine minutes ago", "Updated nine minutes ago", "9 mins ago")]
	[InlineData("en", 10, "10 minutes ago", "Updated 10 minutes ago", "10 mins ago")]
	[InlineData("en-US", 125, "just over two hours ago", "Updated just over two hours ago", "2 hrs ago")]
	[InlineData("en", 135, "over two hours ago", "Updated over two hours ago", "2 hrs ago")]
	[InlineData("en", 165, "almost three hours ago", "Updated almost three hours ago", "2 hrs ago")]
	[InlineData("en", 2880, "two days ago", "Updated two days ago", "2 days ago")]
	[InlineData("en", 10500, "just over one week ago", "Updated just over one week ago", "Dec 5, 2026")]
	[InlineData("ar", 60, "منذ ساعة", "حُدِّث منذ ساعة", "منذ ساعة")]
	[InlineData("ar", 120, "منذ ساعتين", "حُدِّث منذ ساعتين", "منذ ساعتين")]
	[InlineData("ar", 3, "منذ 3 دقائق", "حُدِّث منذ 3 دقائق", "منذ 3 دقائق")]
	[InlineData("ar", 23, "منذ 23 دقيقة", "حُدِّث منذ 23 دقيقة", "منذ 23 دقيقة")]
	[InlineData("ja", 125, "2時間と少し前", "2時間と少し前に更新", "2時間前")]
	public void LocalizedLabels(string Language, int Minutes, string Relative, string History, string Discussion)
	{
		CultureInfo Previous = CultureInfo.CurrentUICulture;
		try
		{
			CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(Language);
			DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
			DateTimeOffset Posted = Now.AddMinutes(-Minutes);
			Assert.Equal(Relative, TimeAgo.GetRelativeTime(Now, Posted));
			Assert.Equal(History, TimeAgo.GetDetailedTimeAgoString(Now, Posted));
			Assert.Equal(Discussion, TimeAgo.GetDiscussionTime(Now, Posted));
		}
		finally
		{
			CultureInfo.CurrentUICulture = Previous;
		}
	}
}
