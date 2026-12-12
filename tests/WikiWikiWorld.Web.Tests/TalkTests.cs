using System.Globalization;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Infrastructure;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Checks short discussion labels and the roles allowed to manage pinned topics.</summary>
public sealed class TalkTests
{
	/// <summary>Only numeric durations take an elapsed-time suffix. UTC dates decide which day was yesterday.</summary>
	/// <param name="Minutes">Elapsed minutes before the fixed rendering instant.</param>
	/// <param name="Expected">Expected English wording at the boundary.</param>
	[Theory]
	[InlineData(-1, "Just now")]
	[InlineData(0, "Just now")]
	[InlineData(1, "1 min ago")]
	[InlineData(2, "2 mins ago")]
	[InlineData(23, "23 mins ago")]
	[InlineData(59, "59 mins ago")]
	[InlineData(60, "1 hr ago")]
	[InlineData(119, "1 hr ago")]
	[InlineData(120, "2 hrs ago")]
	[InlineData(720, "12 hrs ago")]
	[InlineData(1439, "23 hrs ago")]
	[InlineData(1440, "Yesterday")]
	[InlineData(2161, "2 days ago")]
	[InlineData(8640, "6 days ago")]
	[InlineData(10080, "Dec 5, 2026")]
	public void ShortTimeLabels(int Minutes, string Expected)
	{
		CultureInfo Previous = CultureInfo.CurrentUICulture;
		CultureInfo PreviousFormat = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
			DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
			DateTimeOffset Posted = Now.AddMinutes(-Minutes).ToOffset(TimeSpan.FromHours(9));
			Assert.Equal(Expected, TimeAgo.GetDiscussionTime(Now, Posted));
		}
		finally
		{
			CultureInfo.CurrentUICulture = Previous;
			CultureInfo.CurrentCulture = PreviousFormat;
		}
	}

	/// <summary>Editing rights alone must not give a contributor control over topic ordering.</summary>
	[Fact]
	public void OnlyModerationRolesCanPin()
	{
		Assert.True(AppRoles.Grants(new HashSet<string> { AppRoles.Moderator }, Permission.PinTalkTopics));
		Assert.True(AppRoles.Grants(new HashSet<string> { AppRoles.Administrator }, Permission.PinTalkTopics));
		Assert.False(AppRoles.Grants(new HashSet<string> { AppRoles.SeniorEditor, AppRoles.Bot }, Permission.PinTalkTopics));
		Assert.False(AppRoles.Grants(new HashSet<string>(), Permission.PinTalkTopics));
	}
}
