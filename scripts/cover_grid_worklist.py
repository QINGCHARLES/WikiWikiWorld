"""Build the worklist for adding issue CoverGrids to Magazedia publication articles. Read-only: it never saves.

  python scripts/cover_grid_worklist.py prod            # writes .local/cover-grids/worklist.json and prints a summary
  python scripts/cover_grid_worklist.py dev
  python scripts/cover_grid_worklist.py prod --only 1843,time

It finds every current issue article on the English Magazedia site (an `{{Infobox PublicationIssue` or an
`{{Eyebrow …ISSUE}}` line), reads the publication its infobox `Publication` link names, follows a redirected
publication to its current article, and groups the issues under it. For each publication it records the slugs already
in its CoverGrids, the issues not yet in any grid, and the issues whose title begins with a name other than the
publication's title (a possible significant former name, which the editor must judge). Issues without a
`Publication` link, and links to publications that have no article, are listed separately. The procedure that uses
the worklist is prompts/add-cover-grids.md.
"""

import argparse
import json
from pathlib import Path
import re
import ssl
import sys
import urllib.error
import urllib.parse
import urllib.request

sys.path.insert(0, str(Path(__file__).resolve().parent))
from wiki_api import RepositoryRoot, ResolveTarget, Send, TokenFile  # noqa: E402 (scripts is a folder, not a package)

IssueSearches = ["Infobox PublicationIssue", "ISSUE}}"]
IssueMarker = re.compile(r"(?m)^\s*(?:\{\{Infobox PublicationIssue\b|\{\{Eyebrow [A-Z]*ISSUE\}\})")
PublicationLink = re.compile(r"(?m)^\s*Publication\s*=[^\n]*?\]\(/([^)\s#?]+)\)")
InfoboxField = r"(?m)^\s*{0}\s*=\s*(.*?)\s*\|#\|"
RedirectTarget = re.compile(r"\{\{Redirect\s+/?([^\s}#?]+)")
CoverGridBlock = re.compile(r"(?ms)^[ \t]*\{\{CoverGrid[^\n]*\n(.*?)^[ \t]*\}\}")
Fence = re.compile(r"(?ms)^```.*?^```")


def Get(Environment: str, Path_: str, Token: str) -> tuple[int, dict | list | None]:
    """GET an API path with the saved token and return the status with the decoded JSON body, or None when not 200."""
    Status, Body = Send(Environment, "GET", Path_, None, {"Authorization": f"Bearer {Token}", "Accept": "application/json"})
    return Status, (json.loads(Body) if Status == 200 else None)


def Field(Text: str, Name: str) -> str | None:
    """Return the value of an infobox field written `Name=value |#|`, or None when the field is absent."""
    Match = re.search(InfoboxField.format(re.escape(Name)), Text)
    return Match.group(1) if Match else None


def GridSlugs(Text: str) -> list[str]:
    """Return the issue slugs that start lines inside the article's CoverGrid blocks, in order."""
    Slugs: list[str] = []
    for Block in CoverGridBlock.finditer(Fence.sub("", Text)):
        for Line in Block.group(1).splitlines():
            First = Line.split("|#|")[0].strip()
            if First and "=" not in First:
                Slugs.append(First.lstrip("/"))
    return Slugs


class NoRedirects(urllib.request.HTTPRedirectHandler):
    """Make urllib report a redirect response instead of following it, so its Location header can be read."""

    def redirect_request(self, req, fp, code, msg, headers, newurl):  # noqa: N802 (urllib's method name)
        """Decline to follow the redirect; urllib then raises it as an HTTPError."""
        return None


def RenamedSlug(Environment: str, Slug: str) -> str | None:
    """Return the current slug of an article renamed away from Slug, or None.

    An article moved with the API's NewUrlSlug has no record at its old slug, so the API answers 404; the article page
    at the old address redirects to the new one instead. This asks the page and reads the redirect's target.
    """
    BaseUrl, HostHeader = ResolveTarget(Environment, None)
    Request = urllib.request.Request(BaseUrl + "/" + urllib.parse.quote(Slug), method="GET",
                                     headers={"Host": HostHeader} if HostHeader else {})
    Opener = urllib.request.build_opener(NoRedirects, urllib.request.HTTPSHandler(context=ssl.create_default_context()))
    try:
        with Opener.open(Request, timeout=60):
            return None
    except urllib.error.HTTPError as Error:
        Location = Error.headers.get("Location") if Error.code in (301, 302, 307, 308) else None
    NewSlug = urllib.parse.unquote(urllib.parse.urlsplit(Location).path).strip("/").lower() if Location else ""
    return NewSlug if NewSlug and "/" not in NewSlug and NewSlug != Slug else None


def DesignationFree(Title: str) -> str:
    """Return the publication part of an issue title: the text before ` - `, or, for an issue still titled in the
    older `Name (designation)` form, the text before its final parenthesis."""
    if " - " in Title:
        return Title.split(" - ")[0]
    return re.sub(r"\s*\([^()]*\)\s*$", "", Title)


def ReadPublication(Environment: str, Slug: str, Token: str, Cache: dict[str, dict | None]) -> dict | None:
    """Return the current publication article for a linked slug, following up to five redirects; None when missing."""
    Seen: list[str] = []
    while Slug not in Cache:
        if len(Seen) >= 5 or Slug in Seen:
            return None
        Seen.append(Slug)
        Status, Article = Get(Environment, f"/api/article/{urllib.parse.quote(Slug)}", Token)
        if Article is None or not isinstance(Article, dict):
            NewSlug = RenamedSlug(Environment, Slug) if Status == 404 else None
            if NewSlug is not None:
                Slug = NewSlug
                continue
            Cache[Slug] = None
            break
        Target = RedirectTarget.search(Article["Text"]) if Article.get("Type") == "Redirect" else None
        if Target is None:
            Cache[Slug] = Article
            break
        Slug = Target.group(1).lower()
    Result = Cache[Slug]
    for Alias in Seen:
        Cache[Alias] = Result
    return Result


def Main() -> int:
    """Collect the issues, group them by publication, and write the worklist."""
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Parser.add_argument("environment", choices=["dev", "prod"])
    Parser.add_argument("--only", help="comma-separated publication slugs to keep in the worklist")
    Parser.add_argument("--out", type=Path, default=RepositoryRoot / ".local" / "cover-grids" / "worklist.json")
    Arguments = Parser.parse_args()
    Environment: str = Arguments.environment

    if not TokenFile(Environment).exists():
        print(f"No {Environment} token. Run: python scripts/wiki_api.py status {Environment}", file=sys.stderr)
        return 1
    Token = TokenFile(Environment).read_text(encoding="ascii").strip()

    Candidates: dict[str, str] = {}
    for Query in IssueSearches:
        Status, Results = Get(Environment, "/api/search?Q=" + urllib.parse.quote(Query), Token)
        if Results is None:
            print(f"Search for {Query!r} failed with HTTP {Status}.", file=sys.stderr)
            return 1
        for Result in Results:
            if ":" not in Result["UrlSlug"]:
                Candidates.setdefault(Result["UrlSlug"], Result["Title"])

    Publications: dict[str, dict] = {}
    PublicationCache: dict[str, dict | None] = {}
    NoLink: list[dict] = []
    Missing: dict[str, list[str]] = {}
    for Number, Slug in enumerate(sorted(Candidates), 1):
        if Number % 200 == 0:
            print(f"  read {Number} of {len(Candidates)} candidate issues", file=sys.stderr)
        _, Issue = Get(Environment, f"/api/article/{urllib.parse.quote(Slug)}", Token)
        if not isinstance(Issue, dict):
            continue
        Text = Fence.sub("", Issue["Text"].replace("\r\n", "\n"))
        # Cover file articles quote their issue's infobox, so only ordinary articles count as issues.
        if Issue.get("Type") != "Article" or not IssueMarker.search(Text):
            continue
        Entry = {"Slug": Issue["UrlSlug"], "Title": Issue["Title"], "Issue": Field(Text, "Issue"),
                 "CoverDate": Field(Text, "CoverDate")}
        Link = PublicationLink.search(Text)
        if Link is None:
            NoLink.append(Entry)
            continue
        Publication = ReadPublication(Environment, Link.group(1).lower(), Token, PublicationCache)
        if Publication is None:
            Missing.setdefault(Link.group(1).lower(), []).append(Issue["UrlSlug"])
            continue
        Record = Publications.get(Publication["UrlSlug"])
        if Record is None:
            PublicationText = Publication["Text"].replace("\r\n", "\n")
            Record = Publications[Publication["UrlSlug"]] = {
                "Slug": Publication["UrlSlug"], "Title": Publication["Title"],
                "Eyebrow": (re.findall(r"\{\{Eyebrow ([A-Z]+)\}\}", PublicationText) or [None])[0],
                "IssueHeadings": [Heading.strip() for Heading in re.findall(r"(?m)^[ \t]*## +(.*)$", PublicationText)
                                  if re.search(r"\b(?:issues?|covers?)\b", Heading, re.IGNORECASE)],
                "GridSlugs": GridSlugs(PublicationText), "LinkedAs": [], "Issues": []}
        if Link.group(1).lower() != Record["Slug"] and Link.group(1).lower() not in Record["LinkedAs"]:
            Record["LinkedAs"].append(Link.group(1).lower())
        Prefix = DesignationFree(Issue["Title"])
        Entry["OldStyleTitle"] = " - " not in Issue["Title"]
        Entry["InGrid"] = Issue["UrlSlug"] in Record["GridSlugs"]
        Entry["OtherName"] = Prefix if Prefix != Record["Title"] else None
        Record["Issues"].append(Entry)

    Wanted = {Slug.strip().lower() for Slug in Arguments.only.split(",")} if Arguments.only else None
    Ordered = sorted((Record for Record in Publications.values() if Wanted is None or Record["Slug"] in Wanted),
                     key=lambda Record: (-len(Record["Issues"]), Record["Slug"]))
    for Record in Ordered:
        Record["IssueCount"] = len(Record["Issues"])
        Record["ToAdd"] = sum(1 for Entry in Record["Issues"] if not Entry["InGrid"])
        Record["OldStyleTitles"] = sum(1 for Entry in Record["Issues"] if Entry["OldStyleTitle"])
        Record["OtherNames"] = sorted({Entry["OtherName"] for Entry in Record["Issues"] if Entry["OtherName"]})
        Known = {Entry["Slug"] for Entry in Record["Issues"]}
        Record["GridSlugsNotFound"] = [Slug for Slug in Record["GridSlugs"] if Slug not in Known]

    Arguments.out.parent.mkdir(parents=True, exist_ok=True)
    Arguments.out.write_text(json.dumps({"Environment": Environment, "Publications": Ordered,
                                         "IssuesWithoutPublicationLink": NoLink,
                                         "LinkedPublicationsWithoutArticle": Missing},
                                        ensure_ascii=False, indent=1), encoding="utf-8")

    print(f"{len(Ordered)} publications, {sum(R['IssueCount'] for R in Ordered)} issues, "
          f"{sum(R['ToAdd'] for R in Ordered)} not yet in a grid; "
          f"{sum(1 for R in Ordered if R['OtherNames'])} with issues under another name; "
          f"largest {Ordered[0]['IssueCount'] if Ordered else 0}.")
    print(f"{sum(R['OldStyleTitles'] for R in Ordered)} issues in "
          f"{sum(1 for R in Ordered if R['OldStyleTitles'])} publications still have titles without ' - ' "
          "(not yet normalized; renaming them later changes their slugs).")
    print(f"{len(NoLink)} issues have no Publication link; "
          f"{len(Missing)} linked publications have no article ({sum(len(V) for V in Missing.values())} issues).")
    print(f"Wrote {Arguments.out}")
    return 0


if __name__ == "__main__":
    sys.exit(Main())
