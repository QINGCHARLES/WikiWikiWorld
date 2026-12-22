using System.Text.RegularExpressions;

namespace WikiWikiWorld.Web.Services;

/// <summary>The cover date an issue's title ends with: a span of days, or a whole month.</summary>
/// <param name="Start">The first day covered.</param>
/// <param name="End">The last day covered.</param>
/// <param name="IsWholeMonth">Whether the title names only a month and year.</param>
public readonly partial record struct IssueCoverDate(DateOnly Start, DateOnly End, bool IsWholeMonth)
{
	private const string Months = "January|February|March|April|May|June|July|August|September|October|November|December";

	/// <summary>The longest span, in days, still treated as one issue's week.</summary>
	private const int MaxSpanDays = 16;

	/// <summary>
	/// Reads the date from the last part of a title such as <c>The Economist - 16-22 December 1967</c>. Titles that
	/// name a season, a year or several months have no usable date.
	/// </summary>
	/// <param name="Title">The article title, in the <c>Publication - Number - Date</c> convention.</param>
	/// <returns>The date, or <see langword="null"/> when the title carries none.</returns>
	public static IssueCoverDate? FromTitle(string Title)
	{
		int Separator = Title.LastIndexOf(" - ", StringComparison.Ordinal);
		if (Separator < 0 || DateRegex().Match(Title, Separator + 3) is not { Success: true } Match)
		{
			return null;
		}

		int EndYear = int.Parse(Match.Groups["endyear"].Value, CultureInfo.InvariantCulture);
		int EndMonth = ParseMonth(Match.Groups["endmonth"].Value);
		if (!Match.Groups["endday"].Success)
		{
			DateOnly First = new(EndYear, EndMonth, 1);
			return new(First, First.AddMonths(1).AddDays(-1), IsWholeMonth: true);
		}

		int StartYear = Match.Groups["startyear"].Success ? int.Parse(Match.Groups["startyear"].Value, CultureInfo.InvariantCulture) : EndYear;
		int StartMonth = Match.Groups["startmonth"].Success ? ParseMonth(Match.Groups["startmonth"].Value) : EndMonth;
		if (!TryCreate(EndYear, EndMonth, Match.Groups["endday"].Value, out DateOnly End))
		{
			return null;
		}

		DateOnly Start = End;
		if (Match.Groups["startday"].Success && !TryCreate(StartYear, StartMonth, Match.Groups["startday"].Value, out Start))
		{
			return null;
		}

		return End >= Start && End.DayNumber - Start.DayNumber <= MaxSpanDays ? new(Start, End, IsWholeMonth: false) : null;
	}

	/// <summary>Converts an English month name to its number.</summary>
	/// <param name="Name">The full month name.</param>
	/// <returns>1 for January to 12 for December.</returns>
	private static int ParseMonth(string Name) => Array.IndexOf(CultureInfo.InvariantCulture.DateTimeFormat.MonthNames, Name) + 1;

	/// <summary>Builds a date from printed parts, refusing days the month does not have.</summary>
	/// <param name="Year">The four-digit year.</param>
	/// <param name="Month">The month number.</param>
	/// <param name="Day">The day of the month as printed.</param>
	/// <param name="Date">Receives the date.</param>
	/// <returns><see langword="true"/> when the day exists.</returns>
	private static bool TryCreate(int Year, int Month, string Day, out DateOnly Date)
	{
		int DayNumber = int.Parse(Day, CultureInfo.InvariantCulture);
		bool Exists = DayNumber >= 1 && DayNumber <= DateTime.DaysInMonth(Year, Month);
		Date = Exists ? new(Year, Month, DayNumber) : default;
		return Exists;
	}

	/// <summary>Matches "March 1980", "21 December 2015", "16-22 December 1967", "30 April-6 May 2012" and spans across a year end.</summary>
	/// <returns>A matcher anchored at the given start and the title's end.</returns>
	[GeneratedRegex(@"\G(?:(?:(?<startday>\d{1,2})(?: (?<startmonth>" + Months + @")(?: (?<startyear>[12]\d{3}))?)?-)?(?<endday>\d{1,2}) )?(?<endmonth>" + Months + @") (?<endyear>[12]\d{3})\z", RegexOptions.CultureInvariant)]
	private static partial Regex DateRegex();
}
