"""Plan and apply mechanical repairs to issue articles that break the issue prompt's layout and naming rules.

Written after the 2 December 2026 audit of MaggieTheBot's articles (doc/maggie-repair-2026-12-02.md). For each
issue article named in a slug list, `plan` reads the live article and its cover files and works out:

- cover File articles moved to `cover-of-[issue slug]` (alternates `-alternate-no-N`) and titled
  "Cover of [issue title]" (" (Alternate №N)"), with the article's `CoverImage=file:` references following them;
- the DownloadsBox, CoverCarousel and infobox (and the citations paragraph after them) moved from above the first
  paragraph to directly after it (issue prompt, section 6);
- the infobox `Issue` field set to the title's designation when it names the same numbers in another form
  ("Issue 35" for "№ 35"; section 2, "Everywhere the same");
- the display title's first line replaced by the publication's display title when it repeats the publication's
  plain title (a logo or styled name was left out).

Anything the rules cannot settle (an unexpected block before the first paragraph, an infobox Issue with other
numbers, a target slug already in use) is reported as a problem and that part is left for a person or agent. Captions
are left alone: whether one is allowed (a split run, a subscriber cover) or only repeats the image needs judgment.

    python scripts/repair_issue_layout.py plan prod --slugs .local/maggie-issue-slugs-20261202.txt --out .local/maggie-repair/plan.json
    python scripts/repair_issue_layout.py apply dev .local/maggie-repair/plan.json --only some-slug
    python scripts/repair_issue_layout.py apply prod .local/maggie-repair/plan.json --log .local/maggie-repair/apply.log

`apply` reads each article again and skips it if its text, title or display title changed since the plan. It moves
the cover files first, then saves the article; if the article save fails, it moves the files back.
"""

from __future__ import annotations

import argparse
import http.client
import json
import re
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import wiki_api  # noqa: E402

RevisionReason = "Repair issue layout and cover files to the issue prompt (issue prompt 21; audit of 2 December 2026)"
FileRevisionReason = "Move cover file to the issue prompt's slug and title (issue prompt 21, section 2)"
HeaderDirectives = ("{{ShortDescription", "{{Eyebrow", "{{Subtitle", "{{TitleSuffix", "{{Hatnote", "{{About")
BoxDirectives = ("{{DownloadsBox", "{{CoverCarousel", "{{Infobox")
CitationsOnlyRegex = re.compile(r"(?:\{\{Citation\b[^{}]*\}\}\s*)+")
CarouselRegex = re.compile(r"\{\{CoverCarousel\b(.*?)\}\}", re.S)
CoverImageRegex = re.compile(r"CoverImage=file:([a-z0-9][a-z0-9-]*)")
IssueFieldRegex = re.compile(r"^(Issue=)(.*?)(\s*\|#\||\s*$)", re.M)
DesignationRegex = re.compile(r"^(№|Vol\.|Issue\b)")


def Headers(Environment: str) -> dict[str, str]:
    """Return the bearer-token headers for an environment's saved token."""
    Token = wiki_api.TokenFile(Environment).read_text(encoding="ascii").strip()
    return {"Authorization": f"Bearer {Token}", "Accept": "application/json"}


def GetArticle(Environment: str, Slug: str) -> dict | None:
    """Read one current article through the API; None when it does not exist.

    A dropped connection is retried up to three times, since a read changes nothing. Writes are never retried: one
    that timed out may still have been saved.
    """
    for Attempt in range(4):
        try:
            Status, Text = wiki_api.Send(Environment, "GET", "/api/article/" + Slug, None, Headers(Environment))
            break
        except (OSError, http.client.HTTPException):
            if Attempt == 3:
                raise
            time.sleep(2 * (Attempt + 1))
    if Status == 404:
        return None
    if Status != 200:
        raise RuntimeError(f"GET {Slug}: {Status} {Text[:200]}")
    return json.loads(Text)


def PutArticle(Environment: str, Slug: str, Live: dict, Title: str, DisplayTitle: str | None, Text: str, Reason: str,
               NewSlug: str | None = None) -> tuple[int, str]:
    """Save a new revision of an article, keeping its type and file, optionally moving it to a new slug.

    Returns status 0 when the connection failed, because the save may or may not have happened; the caller reads the
    article again to find out.
    """
    Body = {"CanonicalArticleId": Live["CanonicalArticleId"], "Title": Title, "DisplayTitle": DisplayTitle,
            "Type": Live["Type"], "CanonicalFileId": Live.get("CanonicalFileId"), "Text": Text, "RevisionReason": Reason}
    if NewSlug:
        Body["NewUrlSlug"] = NewSlug
    try:
        return wiki_api.Send(Environment, "PUT", "/api/article/" + Slug, json.dumps(Body, ensure_ascii=False).encode("utf-8"),
                             {**Headers(Environment), "Content-Type": "application/json"})
    except (OSError, http.client.HTTPException) as Error:
        return 0, f"connection failed: {Error}"


def SplitBlocks(Text: str) -> list[str]:
    """Split article text into blank-line-separated blocks, without their separators."""
    return [B for B in re.split(r"\n[ \t]*\n", Text.strip("\n")) if B.strip()]


def MoveBoxesBelowFirstParagraph(Text: str) -> tuple[str, str | None]:
    """Move side boxes that sit above the first prose paragraph to directly after it.

    Returns the new text (unchanged when nothing moves) and a problem description when the opening is not the simple
    header, boxes, paragraph shape this repair understands.
    """
    Blocks = SplitBlocks(Text)
    Index = 0
    while Index < len(Blocks) and Blocks[Index].startswith(HeaderDirectives):
        Index += 1
    Run: list[str] = []
    while Index < len(Blocks) and (Blocks[Index].startswith(BoxDirectives) or (Run and CitationsOnlyRegex.fullmatch(Blocks[Index].strip()))):
        Run.append(Blocks[Index])
        Index += 1
    if not Run:
        return Text, None
    if Index >= len(Blocks) or Blocks[Index].startswith("{{"):
        Following = Blocks[Index][:40] if Index < len(Blocks) else "the end of the text"
        return Text, f"boxes above the first paragraph are followed by {Following!r}, not a paragraph"
    for Box in Run:
        if Box.count("{{") != Box.count("}}"):
            return Text, "a box above the first paragraph has unbalanced braces"
    Paragraph = Blocks[Index]
    Head = Blocks[:Index - len(Run)]
    New = Head + [Paragraph] + Run + Blocks[Index + 1:]
    return "\n\n".join(New) + ("\n" if Text.endswith("\n") else ""), None


def TitleDesignation(Title: str) -> str | None:
    """Return the designation parts of an issue title (№, Vol., or a branded Issue form) joined by " - "."""
    Parts = [P for P in Title.split(" - ")[1:] if DesignationRegex.match(P)]
    return " - ".join(Parts) or None


def NormalizeIssueField(Text: str, Title: str) -> tuple[str, str | None]:
    """Set the infobox Issue field to the title's designation when it names the same numbers another way."""
    Designation = TitleDesignation(Title)
    Match = IssueFieldRegex.search(Text)
    if not Designation or not Match or Match.group(2).strip() == Designation:
        return Text, None
    Value = Match.group(2).strip()
    if [int(N) for N in re.findall(r"\d+", Value)] != [int(N) for N in re.findall(r"\d+", Designation)]:
        return Text, f"infobox Issue={Value!r} does not name the same numbers as the title's {Designation!r}"
    return Text[:Match.start(2)] + Designation + Text[Match.end(2):], None


def PlanOne(Environment: str, Slug: str, PublicationCache: dict[str, dict | None]) -> dict:
    """Work out the repairs for one issue article."""
    Live = GetArticle(Environment, Slug)
    if Live is None:
        return {"slug": Slug, "status": "missing"}
    Text, Title, Display = Live["Text"], Live["Title"], Live.get("DisplayTitle")
    Entry: dict = {"slug": Slug, "title": Title, "display": Display, "text": Text, "changes": [], "problems": [], "files": []}
    New = Text

    # Cover files: move each to the prompt's slug and title, and point the carousel at it.
    Carousel = CarouselRegex.search(New)
    for Number, OldFile in enumerate(CoverImageRegex.findall(Carousel.group(1)) if Carousel else []):
        WantSlug = f"cover-of-{Slug}" + (f"-alternate-no-{Number}" if Number else "")
        WantTitle = f"Cover of {Title}" + (f" (Alternate №{Number})" if Number else "")
        FileArticle = GetArticle(Environment, OldFile)
        if FileArticle is None:
            Entry["problems"].append(f"cover file {OldFile} does not exist")
            continue
        if OldFile == WantSlug and FileArticle["Title"] == WantTitle:
            continue
        if OldFile != WantSlug and GetArticle(Environment, WantSlug) is not None:
            Entry["problems"].append(f"cover file {OldFile} should be {WantSlug}, which already exists")
            continue
        Entry["files"].append({"slug": OldFile, "title": FileArticle["Title"], "newSlug": WantSlug, "newTitle": WantTitle})
        if OldFile != WantSlug:
            New = re.sub(rf"file:{re.escape(OldFile)}(?![a-z0-9-])", f"file:{WantSlug}", New)
            Entry["changes"].append(f"cover {OldFile} -> {WantSlug}")
        else:
            Entry["changes"].append(f"retitle cover {OldFile}")

    Moved, Problem = MoveBoxesBelowFirstParagraph(New)
    if Problem:
        Entry["problems"].append(Problem)
    elif Moved != New:
        New = Moved
        Entry["changes"].append("boxes below first paragraph")

    Fixed, Problem = NormalizeIssueField(New, Title)
    if Problem:
        Entry["problems"].append(Problem)
    elif Fixed != New:
        New = Fixed
        Entry["changes"].append("infobox Issue matches title")

    # Display title: the publication's display title in place of its plain title on the first line.
    NewDisplay = Display
    PublicationLink = re.search(r"^Publication=\[[^\]]*\]\(/([^)\s]+)\)", New, re.M)
    if Display and PublicationLink:
        PublicationSlug = PublicationLink.group(1)
        if PublicationSlug not in PublicationCache:
            PublicationCache[PublicationSlug] = GetArticle(Environment, PublicationSlug)
        Publication = PublicationCache[PublicationSlug]
        First, _, Rest = Display.partition("\n")
        if Publication and Publication.get("DisplayTitle") and First.casefold() == Publication["Title"].casefold() \
                and Publication["DisplayTitle"] != First:
            NewDisplay = Publication["DisplayTitle"] + ("\n" + Rest if Rest else "")
            Entry["changes"].append("display title uses the publication's")

    Entry["newText"], Entry["newDisplay"] = New, NewDisplay
    Entry["status"] = "ready" if Entry["changes"] else "nothing"
    return Entry


def Plan(Arguments: argparse.Namespace) -> int:
    """Read every listed article and write the plan."""
    Slugs = [S.strip() for S in Path(Arguments.slugs).read_text(encoding="utf-8").splitlines() if S.strip()]
    Cache: dict[str, dict | None] = {}
    Entries = []
    for Count, Slug in enumerate(Slugs, 1):
        Entries.append(PlanOne(Arguments.environment, Slug, Cache))
        if Count % 50 == 0:
            print(f"{Count}/{len(Slugs)}", file=sys.stderr)
    Path(Arguments.out).parent.mkdir(parents=True, exist_ok=True)
    Path(Arguments.out).write_text(json.dumps(Entries, ensure_ascii=False, indent=1), encoding="utf-8", newline="\n")
    Statuses: dict[str, int] = {}
    for E in Entries:
        Statuses[E["status"]] = Statuses.get(E["status"], 0) + 1
    print(Statuses, "with problems:", sum(1 for E in Entries if E.get("problems")))
    return 0


def Apply(Arguments: argparse.Namespace) -> int:
    """Apply the ready entries of a plan: move the cover files, then save the article."""
    Environment = Arguments.environment
    Entries = [E for E in json.loads(Path(Arguments.plan).read_text(encoding="utf-8")) if E["status"] == "ready"]
    if Arguments.only:
        Wanted = set(Arguments.only.split(","))
        Entries = [E for E in Entries if E["slug"] in Wanted]
    Log = open(Arguments.log, "a", encoding="utf-8") if Arguments.log else sys.stdout
    Done = Skipped = Failed = 0
    for E in Entries:
        Live = GetArticle(Environment, E["slug"])
        if Live is None or Live["Text"] != E["text"] or Live["Title"] != E["title"] or Live.get("DisplayTitle") != E["display"]:
            Skipped += 1
            print(f"SKIP {E['slug']}: changed or missing since the plan", file=Log)
            continue
        Moved: list[tuple[dict, dict]] = []
        FileFailure = None
        for F in E["files"]:
            FileLive = GetArticle(Environment, F["slug"])
            if FileLive is None or FileLive["Title"] != F["title"]:
                FileFailure = f"file {F['slug']} changed or missing since the plan"
                break
            Status, Body = PutArticle(Environment, F["slug"], FileLive, F["newTitle"], FileLive.get("DisplayTitle"), FileLive["Text"],
                                      FileRevisionReason, F["newSlug"] if F["newSlug"] != F["slug"] else None)
            if Status == 0:
                # The connection dropped: the move happened only if the file now answers at its new slug and title.
                After = GetArticle(Environment, F["newSlug"])
                Status = 200 if After is not None and After["Title"] == F["newTitle"] else Status
            if not 200 <= Status < 300:
                FileFailure = f"file {F['slug']}: {Status} {Body[:200]}"
                break
            Moved.append((F, FileLive))
        if FileFailure is None:
            Status, Body = PutArticle(Environment, E["slug"], Live, E["title"], E["newDisplay"], E["newText"], RevisionReason)
            if Status == 0:
                After = GetArticle(Environment, E["slug"])
                if After is not None and After["Text"] == E["newText"]:
                    Status, Body = 200, '{"Warnings": ["(connection dropped; the save was confirmed by reading it back)"]}'
            if 200 <= Status < 300:
                Done += 1
                Warnings = json.loads(Body).get("Warnings", [])
                print(f"OK   {E['slug']}: {'; '.join(E['changes'])}" + (f" WARNINGS {Warnings}" if Warnings else ""), file=Log)
                Log.flush()
                time.sleep(0.1)
                continue
            FileFailure = f"article: {Status} {Body[:200]}"
        # Put back any file already moved, so the unchanged article still finds its covers.
        for F, FileLive in reversed(Moved):
            Back = GetArticle(Environment, F["newSlug"])
            if Back is not None:
                PutArticle(Environment, F["newSlug"], Back, F["title"], FileLive.get("DisplayTitle"), FileLive["Text"],
                           "Undo cover move after a failed article update", F["slug"] if F["newSlug"] != F["slug"] else None)
        Failed += 1
        print(f"FAIL {E['slug']}: {FileFailure}", file=Log)
        Log.flush()
    print(f"{Done} repaired, {Skipped} skipped, {Failed} failed")
    return 1 if Failed else 0


def Main() -> int:
    """Command-line entry point."""
    sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Commands = Parser.add_subparsers(dest="command", required=True)
    PlanCommand = Commands.add_parser("plan", help="read the listed articles and write the repair plan")
    PlanCommand.add_argument("environment", choices=["dev", "prod"])
    PlanCommand.add_argument("--slugs", required=True, help="text file with one issue article slug per line")
    PlanCommand.add_argument("--out", required=True)
    ApplyCommand = Commands.add_parser("apply", help="apply the ready entries of a plan")
    ApplyCommand.add_argument("environment", choices=["dev", "prod"])
    ApplyCommand.add_argument("plan")
    ApplyCommand.add_argument("--only", help="comma-separated slugs to apply")
    ApplyCommand.add_argument("--log")
    Arguments = Parser.parse_args()
    return Plan(Arguments) if Arguments.command == "plan" else Apply(Arguments)


if __name__ == "__main__":
    sys.exit(Main())
