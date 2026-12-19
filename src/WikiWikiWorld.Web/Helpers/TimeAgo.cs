namespace WikiWikiWorld.Web.Helpers;

/// <summary>
/// Helper class for calculating relative time strings, in the request's UI language.
/// </summary>
/// <remarks>
/// Article, history and profile labels share sentence patterns, plural forms and localized counts.
/// Discussion labels keep numeric counts and shorter units to fit topic lists.
/// </remarks>
public static class TimeAgo
{
	/// <summary>Formats a short discussion timestamp, using the site's UTC calendar for day labels.</summary>
	/// <param name="CurrentTime">The instant the page was rendered.</param>
	/// <param name="Posted">Creation time of the topic or reply.</param>
	/// <returns>Elapsed minutes or hours, yesterday, recent days, or a calendar date for older posts.</returns>
	public static string GetDiscussionTime(DateTimeOffset CurrentTime, DateTimeOffset Posted)
	{
		TimeSpan Age = CurrentTime - Posted;
		if (Age.TotalMinutes < 1)
			return SharedResource.Text("Just now");

		if (Age.TotalHours < 1)
			return SharedResource.Plural("Talk.MinutesAgo", Age.Minutes);

		if (Age.TotalDays < 1)
			return SharedResource.Plural("Talk.HoursAgo", Age.Hours);

		int Days = (CurrentTime.UtcDateTime.Date - Posted.UtcDateTime.Date).Days;
		return Days switch
		{
			1 => SharedResource.Text("Yesterday"),
			< 7 => SharedResource.Format("{0} ago", SharedResource.Plural("TimeAgo.Day", Days)),
			_ => UiFormat.Date(Posted.ToUniversalTime(), "MMM d, yyyy", "d")
		};
	}

	/// <summary>
	/// How the relative time is qualified, decided by how far the secondary unit is towards the next primary unit.
	/// </summary>
	private enum Qualifier
	{
		/// <summary>Under a minute.</summary>
		LessThanMinute,

		/// <summary>Exactly one unit count, with no secondary unit.</summary>
		Single,

		/// <summary>A primary and a secondary unit, such as "two hours, five minutes".</summary>
		Pair,

		/// <summary>Up to a quarter of the way to the next primary unit.</summary>
		JustOver,

		/// <summary>A quarter to three quarters of the way to the next primary unit.</summary>
		Over,

		/// <summary>At least three quarters of the way to the next primary unit.</summary>
		Almost
	}

	/// <summary>
	/// Calculates a detailed human-readable time difference string between two DateTimeOffset values.
	/// Includes multi-unit precision and appropriate qualifiers based on progress toward the next unit.
	/// </summary>
	/// <param name="CurrentTime">The current time (typically DateTimeOffset.Now)</param>
	/// <param name="UpdateTime">The time when the update occurred</param>
	/// <returns>
	/// A sentence such as "Updated just over two hours ago" in English, or its translation for the current UI culture.
	/// </returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="CurrentTime"/> is before <paramref name="UpdateTime"/>.</exception>
	public static string GetDetailedTimeAgoString(DateTimeOffset CurrentTime, DateTimeOffset UpdateTime) =>
		SharedResource.Format("Updated {0}", GetRelativeTime(CurrentTime, UpdateTime));

	/// <summary>
	/// Describes how long ago an instant was without the "Updated" prefix, such as "just over two hours ago".
	/// </summary>
	/// <param name="CurrentTime">The current time.</param>
	/// <param name="UpdateTime">The earlier instant.</param>
	/// <returns>The relative phrase in the current UI culture; English is lower case.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="CurrentTime"/> is before <paramref name="UpdateTime"/>.</exception>
	public static string GetRelativeTime(DateTimeOffset CurrentTime, DateTimeOffset UpdateTime)
	{
		(Qualifier Kind, TimeUnit Primary, TimeUnit Secondary) = Describe(CurrentTime, UpdateTime);
		return FormatLocalized(Kind, Primary, Secondary);
	}

	/// <summary>
	/// Chooses the units and qualifier that describe the gap between two instants.
	/// </summary>
	/// <param name="CurrentTime">The current time.</param>
	/// <param name="UpdateTime">The earlier instant.</param>
	/// <returns>The qualifier, the largest non-zero unit and the next non-zero unit (default when there is none).</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="CurrentTime"/> is before <paramref name="UpdateTime"/>.</exception>
	private static (Qualifier Kind, TimeUnit Primary, TimeUnit Secondary) Describe(DateTimeOffset CurrentTime, DateTimeOffset UpdateTime)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(CurrentTime, UpdateTime, nameof(CurrentTime));

		TimeSpan Difference = CurrentTime - UpdateTime;
		if (Difference.TotalMinutes < 1)
			return (Qualifier.LessThanMinute, default, default);

		TimeUnit[] TimeUnits = CalculateTimeUnits(CurrentTime, UpdateTime, Difference);

		// Primary unit: the largest non-zero unit.
		int PrimaryUnitIndex = Array.FindIndex(TimeUnits, u => u.Value > 0);
		if (PrimaryUnitIndex == -1)
			return (Qualifier.LessThanMinute, default, default);

		TimeUnit PrimaryUnit = TimeUnits[PrimaryUnitIndex];

		// Secondary unit: the next largest non-zero unit, never seconds under minutes.
		int SecondaryUnitIndex = -1;
		for (int i = PrimaryUnitIndex + 1; i < TimeUnits.Length; i++)
		{
			if (TimeUnits[i].Value > 0 && !(PrimaryUnit.Name == "minute" && TimeUnits[i].Name == "second"))
			{
				SecondaryUnitIndex = i;
				break;
			}
		}

		TimeUnit SecondaryUnit = SecondaryUnitIndex == -1 ? default : TimeUnits[SecondaryUnitIndex];
		// With no whole days left in a week, for example, hours must not be divided by seven as days.
		if (SecondaryUnitIndex > PrimaryUnitIndex + 1)
			return (Qualifier.JustOver, PrimaryUnit, SecondaryUnit);

		double PercentToNext = SecondaryUnitIndex != -1 && PrimaryUnit.MaxValue > 0
			? SecondaryUnit.Value / PrimaryUnit.MaxValue
			: 0;

		Qualifier Kind = PercentToNext switch
		{
			>= 0.75 => Qualifier.Almost,
			>= 0.25 => Qualifier.Over,
			> 0 => Qualifier.JustOver,
			_ when SecondaryUnitIndex != -1 => Qualifier.Pair,
			_ => Qualifier.Single
		};

		return (Kind, PrimaryUnit, SecondaryUnit);
	}

	/// <summary>
	/// Applies the UI language's sentence pattern to the selected time units.
	/// </summary>
	/// <param name="Kind">The qualifier.</param>
	/// <param name="Primary">The largest unit.</param>
	/// <param name="Secondary">The second unit, used only by <see cref="Qualifier.Pair"/>.</param>
	/// <returns>The translated phrase, such as "منذ ساعتين".</returns>
	private static string FormatLocalized(Qualifier Kind, TimeUnit Primary, TimeUnit Secondary) => Kind switch
	{
		Qualifier.LessThanMinute => SharedResource.Text("less than a minute ago"),
		Qualifier.Almost => SharedResource.Format("almost {0} ago", LocalizedUnit(Primary with { Value = Primary.Value + 1 })),
		Qualifier.Over => SharedResource.Format("over {0} ago", LocalizedUnit(Primary)),
		Qualifier.JustOver => SharedResource.Format("just over {0} ago", LocalizedUnit(Primary)),
		Qualifier.Pair => SharedResource.Format("{0} ago", SharedResource.Format("{0}, {1}", LocalizedUnit(Primary), LocalizedUnit(Secondary))),
		Qualifier.Single => SharedResource.Format("{0} ago", LocalizedUnit(Primary)),
		_ => throw new ArgumentOutOfRangeException(nameof(Kind))
	};

	/// <summary>
	/// Selects the plural form from the numeric value before formatting the count for prose.
	/// </summary>
	/// <param name="Unit">The unit and count selected for the relative phrase.</param>
	/// <returns>A localized unit such as "two hours", "ساعتين" or "2時間".</returns>
	private static string LocalizedUnit(TimeUnit Unit)
	{
		string Pattern = Unit.Name switch
		{
			"year" => SharedResource.PluralPattern("TimeAgo.Year", Unit.Value),
			"month" => SharedResource.PluralPattern("TimeAgo.Month", Unit.Value),
			"week" => SharedResource.PluralPattern("TimeAgo.Week", Unit.Value),
			"day" => SharedResource.PluralPattern("TimeAgo.Day", Unit.Value),
			"hour" => SharedResource.PluralPattern("TimeAgo.Hour", Unit.Value),
			"minute" => SharedResource.PluralPattern("TimeAgo.Minute", Unit.Value),
			_ => SharedResource.PluralPattern("TimeAgo.Second", Unit.Value)
		};
		return string.Format(CultureInfo.CurrentCulture, Pattern, ProseCount(Unit.Value));
	}

	/// <summary>
	/// Represents a time unit with its name, value, and maximum value
	/// </summary>
	private readonly record struct TimeUnit(string Name, int Value, double MaxValue);

	/// <summary>
	/// Calculates all time units from a time difference.
	/// </summary>
	/// <param name="CurrentTime">The current time.</param>
	/// <param name="UpdateTime">The time when the update occurred.</param>
	/// <param name="Difference">The time span difference.</param>
	/// <returns>An array of TimeUnit values for years, months, weeks, days, hours, minutes, and seconds.</returns>
	private static TimeUnit[] CalculateTimeUnits(DateTimeOffset CurrentTime, DateTimeOffset UpdateTime, TimeSpan Difference)
	{
		// Calculate accurate month difference
		int TotalMonthsDifference = CalculateMonthsDifference(CurrentTime.DateTime, UpdateTime.DateTime);
		int YearsDifference = TotalMonthsDifference / 12;
		int RemainingMonths = TotalMonthsDifference % 12;

		return [
			new("year", YearsDifference, 12.0),
			new("month", RemainingMonths, 30.0),
			new("week", (int)(Difference.TotalDays / 7) % 4, 7.0), // Approx 4 weeks in a month
			new("day", (int)Difference.TotalDays % 7, 24.0),
			new("hour", (int)Difference.TotalHours % 24, 60.0),
			new("minute", (int)Difference.TotalMinutes % 60, 60.0),
			new("second", (int)Difference.TotalSeconds % 60, 0.0)  // End of granularity
		];
	}

	/// <summary>
	/// Calculates the number of months between two dates, accounting for partial months.
	/// </summary>
	/// <param name="CurrentDateTime">The current date.</param>
	/// <param name="UpdateDateTime">The update date.</param>
	/// <returns>The number of complete months between the dates.</returns>
	private static int CalculateMonthsDifference(DateTime CurrentDateTime, DateTime UpdateDateTime)
	{
		int MonthsDifference = ((CurrentDateTime.Year - UpdateDateTime.Year) * 12) +
							  (CurrentDateTime.Month - UpdateDateTime.Month);

		// Adjust for day of month to handle partial months correctly
		if (CurrentDateTime.Day < UpdateDateTime.Day)
		{
			MonthsDifference--;
		}

		return Math.Max(0, MonthsDifference);
	}

	/// <summary>
	/// Lets each language spell out small counts or keep digits in conversational timestamps.
	/// </summary>
	/// <param name="Count">The number of elapsed units, after any rounding.</param>
	/// <returns>The localized small count or the usual numeric representation.</returns>
	private static string ProseCount(int Count) => Count switch
	{
		1 => SharedResource.Text("TimeAgo.CountOne"),
		2 => SharedResource.Text("TimeAgo.CountTwo"),
		3 => SharedResource.Text("TimeAgo.CountThree"),
		4 => SharedResource.Text("TimeAgo.CountFour"),
		5 => SharedResource.Text("TimeAgo.CountFive"),
		6 => SharedResource.Text("TimeAgo.CountSix"),
		7 => SharedResource.Text("TimeAgo.CountSeven"),
		8 => SharedResource.Text("TimeAgo.CountEight"),
		9 => SharedResource.Text("TimeAgo.CountNine"),
		_ => Count.ToString(CultureInfo.CurrentCulture)
	};
}
