"""Normalize Magazedia issue titles to the house convention.

An issue title is the publication's article title followed by up to three designation parts, each joined by " - ":

    Publication - № N - Vol. X Issue Y - Date

Inside a part, "/" joins alternatives (two months, two seasons) and "-" joins ranges (days, years, numbers). Titles
carry no parentheses after the publication name, no commas, no en dashes, no abbreviations and no leading zeros.
The rules live in prompts/magazedia-issue.md (section 2, "Choose the article title, slug, and related file names");
this module is their executable form, used by agents before saving and by the bulk rename.

    python scripts/issue_titles.py "Variety" "April 22, 2014"
    python scripts/issue_titles.py "Bloomberg Businessweek" "(February 14–20, 2011)"
    python scripts/issue_titles.py "Tapas" "Issue 12, Summer 2017" --country Spain
    python scripts/issue_titles.py --test

The output gives the title, slug and display title, and any problem a person must settle (text the parser could not
place, or a season that crosses New Year printed with one year).
"""

from __future__ import annotations

import argparse
import re
import sys
import unicodedata
from dataclasses import dataclass, field

Months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October",
          "November", "December"]
MonthLookup = {Name.lower(): Name for Name in Months}
MonthLookup.update({Name[:3].lower(): Name for Name in Months})
MonthLookup.update({"sept": "September", "jun": "June", "jul": "July"})

# Seasons keep the magazine's own word, so Fall stays Fall and Autumn stays Autumn.
Seasons = {"prespring": "Pre-Spring", "prefall": "Pre-Fall", "resort": "Resort", "spring": "Spring", "summer": "Summer", "autumn": "Autumn", "fall": "Fall", "winter": "Winter",
           "christmas": "Christmas", "holiday": "Holiday", "holidays": "Holidays", "easter": "Easter"}
# Spelled-out issue numbers: "Issue Three" is № 3.
NumberWords = ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve",
               "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen", "Twenty"]
# Named one-off periods that take a year: "Yearbook 2020", "Annual 2010".
PeriodNames = {"yearbook": "Yearbook", "annual": "Annual"}

# Countries where the season that crosses New Year is summer, not winter.
SouthernHemisphere = {
    "australia", "new zealand", "south africa", "argentina", "chile", "uruguay", "paraguay", "brazil", "bolivia",
    "peru", "namibia", "botswana", "zimbabwe", "mozambique", "zambia", "lesotho", "eswatini", "swaziland",
    "madagascar", "mauritius", "fiji", "papua new guinea", "samoa", "tonga", "new caledonia", "french polynesia",
}

WordNumberSign = r"(?:Nos?\.?|Nr\.?|Number|Num\.?|Бр\.?|Br\.)"
NumberSign = rf"(?:№|Nº|N°|n°|#|{WordNumberSign})"
IssueWord = r"(?:Issue|Iss\.?)(?:\s*(?:No\.?|Nr\.?|#|№))?"
VolumeWord = r"(?:Volume|Vol\.?|Band|Jahrgang|Jg\.)"
Roman = r"[IVXLC]+"
NumberValue = r"\d{1,3}(?:,\d{3})+(?!\d)|\d+(?:\.\d+)?[A-Za-z]?(?:\s*[-/&]\s*\d+)?"

VolumeRegex = re.compile(
    rf"(?<!\w){VolumeWord}\s*(?P<vol>\d+|{Roman})\b(?:\s*,?\s*(?:{IssueWord}|{NumberSign})\s*(?P<num>{NumberValue}))?",
    re.IGNORECASE)
# Numbering that restarts each year: "2023 Issue 2", or a number and its year joined by a slash, "Issue 01/2013" and
# "No. 3/2019" (issue 1 of 2013, not a double issue 1-2013).
YearIssueRegex = re.compile(
    rf"(?<!\d)(?P<year>(?:18|19|20)\d\d)\s*,?\s*{IssueWord}\s*(?P<num>{NumberValue})"
    rf"|(?:(?<!\w)(?:{IssueWord}|{WordNumberSign})(?![A-Za-z])|№|#)\s*(?P<num2>\d{{1,3}})\s*/\s*(?P<year2>(?:18|19|20)\d\d)(?!\d)",
    re.IGNORECASE)
RunningRegex = re.compile(rf"(?:(?<!\w)(?:{IssueWord}|{WordNumberSign})(?![A-Za-z])|№|Nº|N°|n°|#)\s*(?P<num>{NumberValue})",
                          re.IGNORECASE)


@dataclass
class Normalized:
    """The result of normalizing one issue designation."""

    Parts: list[str] = field(default_factory=list)
    Problems: list[str] = field(default_factory=list)


def RomanToInt(Text: str) -> int:
    """Convert a Roman numeral such as VIII to an integer."""
    Values = {"I": 1, "V": 5, "X": 10, "L": 50, "C": 100}
    Total = 0
    for Index, Character in enumerate(Text.upper()):
        Value = Values[Character]
        Total += -Value if Index + 1 < len(Text) and Values[Text[Index + 1].upper()] > Value else Value
    return Total


def CleanNumber(Text: str) -> str:
    """Drop leading zeros and write a double issue as a hyphenated range: "012/013" becomes "12-13"."""
    Pieces = re.split(r"\s*[-/&]\s*", Text.strip().replace(",", ""))

    def Strip(Piece: str) -> str:
        Match = re.fullmatch(r"0*(\d+)(.*)", Piece)
        return (Match.group(1) + Match.group(2)) if Match else Piece

    return "-".join(Strip(Piece) for Piece in Pieces)


@dataclass
class Point:
    """One date point in a designation: any of day, month, season or period name, and year."""

    Day: int | None = None
    Month: str | None = None
    Season: str | None = None
    Year: int | None = None
    ShortYear: int | None = None


def ParseDate(Text: str, Problems: list[str]) -> list[tuple[str, Point]]:
    """Read the date part of a designation into points, each with the separator that came before it.

    Separators are "-" for a printed range (hyphen or dash) and "/" for alternatives; the first point has "".
    """
    Text = re.sub(r"[‐-―−]", "-", Text)
    Text = re.sub(r"(?<=[A-Za-z])\.", "", Text)
    Text = re.sub(r"\bPre-(?=Spring|Fall)", "Pre", Text, flags=re.IGNORECASE)
    Text = re.sub(r"\b(?:and|&)\b|&", "/", Text, flags=re.IGNORECASE)
    Tokens = re.findall(r"\d+(?:st|nd|rd|th)?|[A-Za-z]+|[-/]", Text)
    Leftover = re.sub(r"\d+(?:st|nd|rd|th)?|[A-Za-z]+|[-/]|[\s,.]", "", Text)
    if Leftover:
        Problems.append(f"unrecognized characters in the date: {Leftover!r}")

    Result: list[tuple[str, Point]] = []
    Separator = ""
    Current = Point()

    def Flush() -> None:
        nonlocal Current, Separator
        if Current != Point():
            Result.append((Separator, Current))
        Current = Point()

    for Token in Tokens:
        Lower = Token.lower()
        if Token in ("-", "/"):
            Flush()
            Separator = Token if not Result or Separator == "" or Token == "/" else Separator
            Separator = Token
            continue
        if Lower in MonthLookup:
            if Current.Month or Current.Season:
                Flush()
                Separator = "/"
            Current.Month = MonthLookup[Lower]
        elif Lower in Seasons or Lower in PeriodNames:
            if Current.Month or Current.Season:
                Flush()
                Separator = "/"
            Current.Season = Seasons.get(Lower) or PeriodNames[Lower]
        elif re.fullmatch(r"\d+(?:st|nd|rd|th)?", Lower):
            Number = int(re.match(r"\d+", Lower).group())
            if len(re.match(r"\d+", Lower).group()) == 4 and 1800 <= Number <= 2099:
                if Current.Year is not None:
                    Flush()
                    Separator = "-"
                Current.Year = Number
            elif Result and Current == Point() and Separator in ("-", "/") and Result[-1][1].Year and not Result[-1][1].Day \
                    and len(Lower) == 2:
                Current.ShortYear = Number
            elif 1 <= Number <= 31 and Current.Day is None and Current.Year is None:
                Current.Day = Number
            else:
                Problems.append(f"unrecognized number in the date: {Token}")
        else:
            Problems.append(f"unrecognized word in the date: {Token}")
    Flush()
    return Result


def RenderDate(Points: list[tuple[str, Point]], SouthernHemisphereFlag: bool, Problems: list[str]) -> str | None:
    """Write parsed date points in the house style, or None when there is no date."""
    if not Points:
        return None

    # Expand two-digit years ("1984-85") and fill missing years and months from the neighbouring points.
    for Index, (Separator, P) in enumerate(Points):
        if P.ShortYear is not None:
            Previous = Points[Index - 1][1].Year
            Century = Previous // 100 * 100
            P.Year = Century + P.ShortYear if Century + P.ShortYear > Previous else Century + 100 + P.ShortYear
            P.ShortYear = None
    for Index in range(len(Points) - 2, -1, -1):
        P, Next = Points[Index][1], Points[Index + 1][1]
        if P.Year is None and Next.Year is not None and (P.Month or P.Season or P.Day):
            P.Year = Next.Year
        if P.Day is not None and P.Month is None and Next.Month is not None:
            P.Month = Next.Month
    for Index in range(1, len(Points)):
        P, Previous = Points[Index][1], Points[Index - 1][1]
        if P.Day is not None and P.Month is None and Previous.Month is not None:
            P.Month = Previous.Month
        if P.Day is not None and P.Year is None and Previous.Year is not None:
            P.Year = Previous.Year

    Only = [P for _, P in Points]
    Separators = [S for S, _ in Points[1:]]

    if any(P.Day is not None for P in Only):
        if len(Only) > 2 or any(P.Day is None or P.Month is None or P.Year is None for P in Only):
            Problems.append("a day range that is not two complete dates")
            return None
        if len(Only) == 1:
            P = Only[0]
            return f"{P.Day} {P.Month} {P.Year}"
        First, Last = Only
        if First.Year != Last.Year:
            return f"{First.Day} {First.Month} {First.Year}-{Last.Day} {Last.Month} {Last.Year}"
        if First.Month != Last.Month:
            return f"{First.Day} {First.Month}-{Last.Day} {Last.Month} {Last.Year}"
        return f"{First.Day}-{Last.Day} {Last.Month} {Last.Year}"

    if any(P.Month for P in Only):
        if any(P.Season for P in Only) or any(P.Year is None or P.Month is None for P in Only):
            Problems.append("a month without a year, or months mixed with seasons")
            return None
        if len(Only) > 2:
            Problems.append(f"{len(Only)} months in one issue date; choose how to write it")
        if len({P.Year for P in Only}) == 1:
            return "/".join(P.Month for P in Only) + f" {Only[0].Year}"
        return "/".join(f"{P.Month} {P.Year}" for P in Only)

    if any(P.Season for P in Only):
        Names: list[str] = []
        for P in Only:
            if P.Season and P.Season not in Names:
                Names.append(P.Season)
        Years = sorted({P.Year for P in Only if P.Year is not None})
        if not Years:
            Problems.append("a season without a year")
            return None
        if len(Years) > 2 or (len(Years) == 2 and Years[1] - Years[0] != 1):
            Problems.append(f"years {Years} for one season")
        if len(Names) > 1 and any(Name in PeriodNames.values() for Name in Names):
            Problems.append("a yearbook or annual mixed with seasons")
        Crossing = "Summer" if SouthernHemisphereFlag else "Winter"
        Rendered = "/".join(Names) + " " + "-".join(str(Year) for Year in Years)
        if len(Years) == 1 and Crossing in Names and (len(Names) == 1 or Names[-1] == Crossing):
            Problems.append(f"{Crossing} crosses New Year here: give both years ({Rendered}-{Years[0] + 1} or "
                            f"{'/'.join(Names)} {Years[0] - 1}-{Years[0]}) if they can be established")
        if len(Years) == 2 and Crossing not in Names:
            Problems.append(f"two years for {'/'.join(Names)}, which does not cross New Year here")
        return Rendered

    Years = [P.Year for P in Only if P.Year is not None]
    if len(Years) == 1:
        return str(Years[0])
    if len(Years) == 2 and Separators in (["-"], ["/"]):
        return f"{Years[0]}-{Years[1]}"
    Problems.append("a date the parser could not arrange")
    return None


NumberingRegex = re.compile(r"^(?P<prefix>[^\W\d_][\w.'’]*(?: [^\W\d_][\w.'’]*)*(?: #| ))(?P<digits>\d+)$")


def ApplyNumbering(Number: str, Numbering: str) -> str:
    """Write a running number in a publication's own printed form.

    Numbering is the publication's IssueNumbering infobox value: the word (and any "#") and an example number whose
    digit count is the zero-padding. With "Issue 01", 2 becomes "Issue 02", 12-13 becomes "Issue 12-13" and 16.5
    becomes "Issue 16.5"; with "Issue #01", 1 becomes "Issue #01".
    """
    Match = NumberingRegex.match(Numbering.strip())
    if not Match:
        raise ValueError(f"IssueNumbering {Numbering!r} is not a word and an example number, such as Issue 01")
    Width = len(Match.group("digits"))

    def Pad(Piece: str) -> str:
        Whole = re.match(r"\d+", Piece)
        return Whole.group().zfill(Width) + Piece[Whole.end():] if Whole else Piece

    return Match.group("prefix") + "-".join(Pad(Piece) for Piece in Number.split("-"))


def NormalizeDesignation(Text: str, Country: str | None = None, Numbering: str | None = None) -> Normalized:
    """Turn any printed or legacy designation ("No. 500, 17 April 2021", "(Vol. 30, No. 46, May 19–25, 2011)")
    into the house-style parts: ["№ 500", "17 April 2021"], ["Vol. 30 Issue 46", "19-25 May 2011"].

    Numbering is the publication's IssueNumbering override, such as "Issue 01"; when given, the running number takes
    that printed form ("Issue 02") instead of "№ 2". Volumes and dates are unaffected.
    """
    Result = Normalized()
    # A spaced ASCII hyphen separates parts in legacy titles; any dash inside a part (often spaced, as in
    # "29 July – 4 August") is a range, so the part separators are read before dashes are unified.
    Remaining = re.sub(r"[()]", " ", Text)
    Remaining = re.sub(rf"\b({IssueWord}|{WordNumberSign})\s+({'|'.join(NumberWords)})\b",
                       lambda m: f"{m.group(1)} {NumberWords.index(m.group(2).capitalize()) + 1}", Remaining,
                       flags=re.IGNORECASE)
    Remaining = re.sub(r"\s+-\s+", " , ", Remaining)
    Remaining = re.sub(r"\s*[‐-―−]\s*", "-", Remaining)

    Running: str | None = None
    VolumePart: str | None = None
    YearIssue: tuple[str, str] | None = None

    Match = VolumeRegex.search(Remaining)
    if Match:
        Volume = Match.group("vol")
        Volume = str(RomanToInt(Volume)) if re.fullmatch(Roman, Volume, re.IGNORECASE) else CleanNumber(Volume)
        VolumePart = f"Vol. {Volume}" + (f" Issue {CleanNumber(Match.group('num'))}" if Match.group("num") else "")
        Remaining = Remaining[:Match.start()] + " , " + Remaining[Match.end():]
        # "Volume 1 - Issue 1": the number can follow as its own part.
        if not Match.group("num"):
            Follow = re.match(rf"\s*,\s*{IssueWord}\s*(?P<num>{NumberValue})", Remaining[Match.start():], re.IGNORECASE)
            if Follow:
                VolumePart += f" Issue {CleanNumber(Follow.group('num'))}"
                Remaining = Remaining[:Match.start()] + " , " + Remaining[Match.start() + Follow.end():]

    Match = YearIssueRegex.search(Remaining)
    if Match and VolumePart is None:
        YearIssue = (f"Issue {CleanNumber(Match.group('num') or Match.group('num2'))}", Match.group("year") or Match.group("year2"))
        Remaining = Remaining[:Match.start()] + " , " + Remaining[Match.end():]

    Match = RunningRegex.search(Remaining)
    if Match:
        Running = f"№ {CleanNumber(Match.group('num'))}"
        Remaining = Remaining[:Match.start()] + " , " + Remaining[Match.end():]
        if RunningRegex.search(Remaining):
            Result.Problems.append("more than one running number")

    if Running and Numbering:
        Running = ApplyNumbering(Running.removeprefix("№ "), Numbering)
    if Running:
        Result.Parts.append(Running)
    if VolumePart:
        Result.Parts.append(VolumePart)
    if YearIssue:
        Result.Parts.append(YearIssue[0])

    DateText = Remaining.replace(",", " ")
    if YearIssue and YearIssue[1] not in DateText:
        DateText += " " + YearIssue[1]
    Southern = (Country or "").strip().lower() in SouthernHemisphere
    Date = RenderDate(ParseDate(DateText, Result.Problems), Southern, Result.Problems) if DateText.strip() else None
    if Date:
        Result.Parts.append(Date)
    if not Result.Parts:
        Result.Problems.append("no issue number or date found")
    return Result


def Slugify(Title: str) -> str:
    """Build a slug under the common rules (section 2): lowercase, accents dropped, "&" as "and", "№" as "no",
    spaces, dashes and slashes as single hyphens, a dot between digits as a hyphen, other punctuation dropped."""
    Text = Title.replace("№", " no ").replace("&", " and ")
    Text = re.sub(r"(?<=\d)\.(?=\d)", "-", Text)
    Text = "".join(Character for Character in unicodedata.normalize("NFKD", Text) if not unicodedata.combining(Character))
    Text = Text.lower()
    Text = re.sub(r"[\s\-‐-―/]+", "-", Text)
    Text = re.sub(r"[^\w-]", "", Text)
    return re.sub(r"-{2,}", "-", Text).strip("-")


def BuildTitle(Publication: str, Parts: list[str]) -> str:
    """Join the publication title and the designation parts with spaced hyphens."""
    return " - ".join([Publication, *Parts])


def BuildDisplayTitle(PublicationTitle: str, PublicationDisplayTitle: str | None, Parts: list[str]) -> str:
    """Put each designation part on its own line under the publication's heading.

    The publication's DisplayTitle replaces its plain title when it carries a logo token or its own line breaks
    (issue prompt, section 2, "Logo").
    """
    Head = PublicationTitle
    if PublicationDisplayTitle and ("[[" in PublicationDisplayTitle or "\n" in PublicationDisplayTitle):
        Head = PublicationDisplayTitle
    return "\n".join([Head, *Parts])


def SelfTest() -> int:
    """Check the normalizer against the formats found in live titles and the archive."""
    Cases = [
        ("April 22, 2014", None, ["22 April 2014"]),
        ("(February 14–20, 2011)", None, ["14-20 February 2011"]),
        ("No. 500, 17 April 2021", None, ["№ 500", "17 April 2021"]),
        ("Vol. 30, No. 46, May 19–25, 2011", None, ["Vol. 30 Issue 46", "19-25 May 2011"]),
        ("Issue 309, Fall 2010", None, ["№ 309", "Fall 2010"]),
        ("Issue 02", None, ["№ 2"]),
        ("No. 001", None, ["№ 1"]),
        ("#165 February 1997", None, ["№ 165", "February 1997"]),
        ("November 18, 2013 – January 2, 2014", None, ["18 November 2013-2 January 2014"]),
        ("No. 639, 29 July – 4 August 2016", None, ["№ 639", "29 July-4 August 2016"]),
        ("March-April 2009", None, ["March/April 2009"]),
        ("March/April 2013", None, ["March/April 2013"]),
        ("December 2014-January 2015", None, ["December 2014/January 2015"]),
        ("Winter 1984-85", None, ["Winter 1984-1985"]),
        ("Winter 2006-2007", None, ["Winter 2006-2007"]),
        ("Fall-Winter 2021-2022", None, ["Fall/Winter 2021-2022"]),
        ("Autumn 2009-Winter 2010", None, ["Autumn/Winter 2009-2010"]),
        ("Spring 2011-Summer 2011", None, ["Spring/Summer 2011"]),
        ("Spring/Summer 2017", None, ["Spring/Summer 2017"]),
        ("Autumn/Winter 2016", None, ["Autumn/Winter 2016"]),
        ("Summer 2019-2020", "Australia", ["Summer 2019-2020"]),
        ("Christmas 2011", None, ["Christmas 2011"]),
        ("Yearbook 2020", None, ["Yearbook 2020"]),
        ("2015", None, ["2015"]),
        ("2019-2020", None, ["2019-2020"]),
        ("Vol. 3 № 10 - October 1995", None, ["Vol. 3 Issue 10", "October 1995"]),
        ("Volume 1 - Issue 1 - September 1975", None, ["Vol. 1 Issue 1", "September 1975"]),
        ("Vol. VIII (2019)", None, ["Vol. 8", "2019"]),
        ("№ 316 - Vol. 41 Issue 8 - August 1994", None, ["№ 316", "Vol. 41 Issue 8", "August 1994"]),
        ("2023 Issue 2", None, ["Issue 2", "2023"]),
        ("Issue 01/2013", None, ["Issue 1", "2013"]),
        ("No. 3/2019, March 2019", None, ["Issue 3", "March 2019"]),
        ("Issue 16.5 (Autumn/Winter 2016)", None, ["№ 16.5", "Autumn/Winter 2016"]),
        ("Nos. 12/13", None, ["№ 12-13"]),
        ("Vol. 29 Issue 1-2 - Spring-Summer 2020", None, ["Vol. 29 Issue 1-2", "Spring/Summer 2020"]),
        ("Jan 1962", None, ["January 1962"]),
        ("01 February 2014", None, ["1 February 2014"]),
        ("19/20 May 2012", None, ["19-20 May 2012"]),
        ("Issue #01, Spring/Summer 2008", None, ["№ 1", "Spring/Summer 2008"]),
        ("Issue No. 06, Spring 2011", None, ["№ 6", "Spring 2011"]),
        ("No. 2,116, 16 April 2017", None, ["№ 2116", "16 April 2017"]),
        ("Issue Three, January 2011", None, ["№ 3", "January 2011"]),
        ("Issue 104, Winter 2016/17", None, ["№ 104", "Winter 2016-2017"]),
        ("No. 17, 2018/2019", None, ["№ 17", "2018-2019"]),
        ("No. 311, Pre-Spring 2011", None, ["№ 311", "Pre-Spring 2011"]),
    ]
    Failures = 0
    for Text, Country, Expected in Cases:
        Got = NormalizeDesignation(Text, Country)
        Unexpected = [Problem for Problem in Got.Problems if "crosses New Year" not in Problem]
        if Got.Parts != Expected or Unexpected:
            Failures += 1
            print(f"FAIL {Text!r}: {Got.Parts} (expected {Expected}); problems {Got.Problems}")
    NumberingCases = [
        ("Issue 02", "Issue 01", ["Issue 02"]),
        ("№ 2 - March 2015", "Issue 01", ["Issue 02", "March 2015"]),
        ("No. 7", "Edition 1", ["Edition 7"]),
        ("Nos. 12/13", "Issue 001", ["Issue 012-013"]),
        ("Vol. 3 Issue 2 - May 2001", "Issue 01", ["Vol. 3 Issue 2", "May 2001"]),
        ("Issue #01, Spring/Summer 2008", "Issue #01", ["Issue #01", "Spring/Summer 2008"]),
    ]
    for Text, Numbering, Expected in NumberingCases:
        Got = NormalizeDesignation(Text, None, Numbering)
        if Got.Parts != Expected or Got.Problems:
            Failures += 1
            print(f"FAIL {Text!r} with numbering {Numbering!r}: {Got.Parts} (expected {Expected}); problems {Got.Problems}")
    Flagged = NormalizeDesignation("Winter 2007")
    if not any("crosses New Year" in Problem for Problem in Flagged.Problems):
        Failures += 1
        print("FAIL Winter 2007 was not flagged as crossing New Year")
    if NormalizeDesignation("Winter 2007", "New Zealand").Problems:
        Failures += 1
        print("FAIL Winter 2007 in New Zealand was flagged")
    SlugCases = [
        ("Interview - January/February 2026", "interview-january-february-2026"),
        ("Playboy (Macedonia) - № 1 - October 2010", "playboy-macedonia-no-1-october-2010"),
        ("LOVE - № 16.5 - Autumn/Winter 2016", "love-no-16-5-autumn-winter-2016"),
        ("Cook's Illustrated - № 98 - May/June 2009", "cooks-illustrated-no-98-may-june-2009"),
        ("La Luna de Metrópoli - № 639 - 29 July-4 August 2016", "la-luna-de-metropoli-no-639-29-july-4-august-2016"),
        ("BYTE - Vol. 1 Issue 1 - September 1975", "byte-vol-1-issue-1-september-1975"),
    ]
    for Title, Expected in SlugCases:
        if Slugify(Title) != Expected:
            Failures += 1
            print(f"FAIL slug {Title!r}: {Slugify(Title)} (expected {Expected})")
    print(f"{len(Cases) + len(NumberingCases) + 2 + len(SlugCases) - Failures} passed, {Failures} failed")
    return 1 if Failures else 0


def Main() -> int:
    """Command-line entry point: normalize one designation, or run the self-test."""
    sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Parser.add_argument("publication", nargs="?", help="the publication article's exact title, such as GQ (UK)")
    Parser.add_argument("designation", nargs="?", help="the issue designation in any printed or legacy form")
    Parser.add_argument("--country", help="the publication's country, for the season that crosses New Year")
    Parser.add_argument("--numbering", help="the publication's IssueNumbering infobox value, such as \"Issue 01\"")
    Parser.add_argument("--display", help="the publication article's DisplayTitle, when it has a logo token")
    Parser.add_argument("--test", action="store_true", help="run the built-in checks")
    Arguments = Parser.parse_args()
    if Arguments.test:
        return SelfTest()
    if not Arguments.publication or not Arguments.designation:
        Parser.error("give the publication title and the designation, or --test")
    Result = NormalizeDesignation(Arguments.designation, Arguments.country, Arguments.numbering)
    Title = BuildTitle(Arguments.publication, Result.Parts)
    print(f"Title:         {Title}")
    print(f"Slug:          {Slugify(Title)}")
    print(f"Display title: {BuildDisplayTitle(Arguments.publication, Arguments.display, Result.Parts)!r}")
    for Problem in Result.Problems:
        print(f"Problem:       {Problem}")
    return 1 if Result.Problems else 0


if __name__ == "__main__":
    sys.exit(Main())
