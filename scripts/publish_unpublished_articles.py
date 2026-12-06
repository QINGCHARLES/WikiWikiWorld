"""Publish a batch of drafted Magazedia articles from unpublished_articles/ in one run.

Drop the drafts' JSON files into unpublished_articles/ (gitignored; the format is prompts/magazedia-batch-handoff.md)
and run this. Each draft passes the gates below or is held: a held file stays in the queue and the summary says why.
A draft that passes is created through scripts/wiki_api.py and its file is deleted. On prod, its entry is also removed
from prompts/husni_magazines.json and its DomainsToPropose are proposed as trusted. Commit the Husni list afterwards.

Before the citation gates, each draft's text is normalized (NormalizeMarkup): MediaWiki markup and infobox keys the
schema lacks are converted to the site's syntax, because the API saves them anyway and only warns afterwards. Before
publishing, a title with accented letters gets the slug the slug rules give (FixAccentedSlug), and "Name (1995)" drops
its year when no other article is called Name (DropFreeYearDisambiguator).

Gates: the JSON has the required fields; the declared prompt versions are the current ones on main; the title has no
"(magazine)"; the text has at least one citation; no citation points at a blocked host (BlockedHostPattern); the slug
is free on the target. --cite-husni adds the draft's Husni entry as a citation to its opening paragraph when the text
does not cite the guide yet, which lets a Husni-only stub through (common rules, section 3, "Samir Husni's guide").

Usage:
  python scripts/publish_unpublished_articles.py --dry-run
  python scripts/publish_unpublished_articles.py --env prod
  python scripts/publish_unpublished_articles.py --env prod --cite-husni unpublished_articles/warbird.json
"""

import argparse
from dataclasses import dataclass, field
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import unicodedata
import urllib.parse

RepositoryRoot = Path(__file__).resolve().parent.parent
WikiApiScript = RepositoryRoot / "scripts" / "wiki_api.py"
DefaultQueueDir = RepositoryRoot / "unpublished_articles"
HusniFile = RepositoryRoot / "prompts" / "husni_magazines.json"
RequiredFields = ("Slug", "Title", "Prompts", "Text")
HusniCitationTitle = "Samir Husni's Guide to New Consumer Magazines"

# Hosts a citation may never point at: the common prompt's prohibited sites (section 3), marketplaces and auctions,
# social media, open blog platforms, forums, and enthusiast index sites earlier batches cited. Matched against the
# URL's host and its subdomains; "forum" also matches a /forum path.
BlockedHostPattern = re.compile(
    r"(^|\.)("
    r"wikipedia\.org|grokipedia\.com|fandom\.com|wikia\.com|reddit\.com"
    r"|ebay\.[a-z.]+|worthpoint\.com|etsy\.com|mercadolivre\.com\.br|mercadolibre\.[a-z.]+|auctions\.yahoo\.co\.jp"
    r"|facebook\.com|instagram\.com|twitter\.com|x\.com|tiktok\.com|pinterest\.[a-z.]+"
    r"|blogspot\.com|wordpress\.com|goodreads\.com"
    r"|99wspeedshop\.com|stangbangers\.com"
    r")$")
ForumPattern = re.compile(r"(^|[./])forums?([./]|$)")

# Infobox Publication keys drafts have used that the schema (src/WikiWikiWorld.Web/InfoboxSchemas/magazedia.json)
# lacks: the key they mean, or None to drop the line (a Husni category is not a field).
InfoboxKeyFixes = {
    "location": "BasedIn", "headquarters": "BasedIn", "founded": "FirstIssue", "first issue": "FirstIssue",
    "launched": "FirstIssue", "final issue": "FinalIssue", "ceased": "FinalIssue", "last issue": "FinalIssue",
    "category": None, "genre": None, "formertitles": None, "former titles": None, "type": None,
}
CitationPattern = re.compile(r"\{\{Citation ([^{}]*?)\}\}")
UrlPattern = re.compile(r"(?:^|\|#\|)\s*url=([^|]+?)\s*(?=\|#\||$)")


@dataclass
class Draft:
    """One queued article: its file, parsed JSON, and the outcome of this run."""

    File: Path
    Data: dict = field(default_factory=dict)
    Status: str = "pending"
    Detail: str = ""


def RunWikiApi(Args: list[str]) -> tuple[int | None, str, str]:
    """Run scripts/wiki_api.py and return (HTTP status from its first stdout line, the rest of stdout, stderr)."""
    Result = subprocess.run([sys.executable, str(WikiApiScript), *Args], cwd=str(RepositoryRoot),
        capture_output=True, text=True, encoding="utf-8")
    Lines = Result.stdout.strip().splitlines()
    try:
        Status = int(Lines[0].strip()) if Lines else None
    except ValueError:
        Status = None
    return Status, "\n".join(Lines[1:] if Status is not None else Lines).strip(), Result.stderr.strip()


def NormalizeTitle(Title: str) -> str:
    """Reduce a magazine title to lowercase letters and digits, with "&" read as "and", for matching Husni entries."""
    return re.sub(r"[^a-z0-9]", "", Title.lower().replace("&", "and"))


def CitedUrls(Text: str) -> list[str]:
    """Return the url values of every Citation block in an article's text."""
    return [Match.group(1) for Citation in CitationPattern.finditer(Text) for Match in UrlPattern.finditer(Citation.group(1))]


def BlockedUrls(Text: str) -> list[str]:
    """Return the cited URLs whose host is blocked or whose host or path marks a forum."""
    Blocked = []
    for Url in CitedUrls(Text):
        Parts = urllib.parse.urlsplit(Url)
        Host = (Parts.hostname or "").lower().removeprefix("www.")
        if BlockedHostPattern.search(Host) or ForumPattern.search(Host) or ForumPattern.search(Parts.path.lower()):
            Blocked.append(Url)
    return Blocked


def FindHusniEntry(Entries: list[dict], Data: dict) -> tuple[int | None, str]:
    """Find a draft's Husni entry by its HusniTitle field, or its Title when it has none.

    Returns (index, "") for a single match, or (None, reason) when there is no entry or more than one.
    """
    Wanted = NormalizeTitle(Data.get("HusniTitle") or Data["Title"])
    Matches = [Index for Index, Entry in enumerate(Entries) if NormalizeTitle(Entry.get("title", "")) == Wanted]
    if len(Matches) == 1:
        return Matches[0], ""
    return None, "no Husni entry" if not Matches else f"{len(Matches)} Husni entries share that title"


def HusniCitation(Entry: dict) -> str | None:
    """Build the Citation block for a Husni entry from its edition and page, or None when the entry lacks them."""
    Edition = re.search(r"\((\d{4})\)", Entry.get("source_book", ""))
    if Edition is None or not Entry.get("book_page"):
        return None
    return (f"{{{{Citation author=Samir Husni |#| title={HusniCitationTitle} |#| year={Edition.group(1)} "
        f"|#| pages={Entry['book_page']}}}}}")


def AddCitationToLead(Text: str, Citation: str) -> str | None:
    """Append a citation to the end of the article's opening paragraph (the first one starting with the bold title).

    Returns the new text, or None when no opening paragraph is found.
    """
    Paragraphs = Text.split("\n\n")
    for Index, Paragraph in enumerate(Paragraphs):
        if Paragraph.lstrip().startswith("***"):
            Paragraphs[Index] = Paragraph.rstrip() + " " + Citation
            return "\n\n".join(Paragraphs)
    return None


def FixInfoboxKeys(Block: str) -> str:
    """Rename or drop Infobox Publication lines whose key the schema lacks, keeping the first value for a renamed key."""
    Lines = Block.split("\n")
    Present = {Line.split("=", 1)[0].strip() for Line in Lines[1:] if "=" in Line}
    Kept = [Lines[0]]
    for Line in Lines[1:]:
        Key = Line.split("=", 1)[0].strip() if "=" in Line else ""
        if Key.lower() not in InfoboxKeyFixes:
            Kept.append(Line)
            continue
        Target = InfoboxKeyFixes[Key.lower()]
        if Target is not None and Target not in Present:
            Kept.append(Target + "=" + Line.split("=", 1)[1])
            Present.add(Target)
    # The last field line must not end with a separator once a trailing line has been dropped.
    for Index in range(len(Kept) - 1, 0, -1):
        if Kept[Index].strip() == "}}":
            if Index > 1:
                Kept[Index - 1] = re.sub(r"\s*\|#\|\s*$", "", Kept[Index - 1])
            break
    return "\n".join(Kept)


def NormalizeMarkup(Text: str) -> str:
    """Convert the MediaWiki habits drafting agents fall into to the site's syntax (common rules, sections 6 and 10).

    Bold and italic apostrophes become asterisks, "== Heading ==" becomes "## Heading", [[Category:X]] becomes
    {{Category X}} and any other [[link]] becomes its name as plain text. Infobox Publication keys the schema lacks are renamed
    or dropped. A text with citations gets its {{Citations}} marker, and {{Stub}} moves after it, before the categories.
    """
    Text = Text.replace("\r\n", "\n")
    Text = re.sub(r"'''''(.+?)'''''", r"***\1***", Text)
    Text = re.sub(r"'''(.+?)'''", r"**\1**", Text)
    Text = re.sub(r"''(.+?)''", r"*\1*", Text)
    Text = re.sub(r"(?m)^(={2,6})\s*(.+?)\s*\1\s*$", lambda M: "#" * len(M.group(1)) + " " + M.group(2), Text)
    Text = re.sub(r"\[\[\s*Category\s*:\s*([^\]|]+?)\s*(?:\|[^\]]*)?\]\]", r"{{Category \1}}", Text)
    # A [[Name|#|file]] masthead is site syntax and stays; a [[Name]] or [[Name|slug]] link keeps only its name.
    Text = re.sub(r"\[\[(?![^\]]*\|#\|)([^\]|]+)(?:\|[^\]]*)?\]\]", r"\1", Text)
    Text = re.sub(r"\{\{Infobox Publication\n.*?\n\}\}", lambda M: FixInfoboxKeys(M.group(0)), Text, flags=re.DOTALL)
    if CitationPattern.search(Text):
        HadStub = re.search(r"(?m)^\{\{Stub\}\}\s*$", Text) is not None
        Text = re.sub(r"(?m)^\{\{Stub\}\}\s*\n?", "", Text)
        if "{{Citations}}" not in Text:
            EndMatter = re.search(r"(?m)^\{\{(?:Category |Categories\}\})", Text)
            Position = EndMatter.start() if EndMatter else len(Text)
            Text = Text[:Position].rstrip() + "\n\n{{Citations}}\n\n" + Text[Position:].lstrip()
        if HadStub:
            Text = Text.replace("{{Citations}}", "{{Citations}}\n\n{{Stub}}", 1)
    return re.sub(r"\n{3,}", "\n\n", Text).strip() + "\n"


def CheckPrompts(Declared: str, Cache: dict[str, str | None]) -> str | None:
    """Return why a draft's declared prompt versions would be refused, or None; each distinct value is checked once."""
    if Declared not in Cache:
        sys.path.insert(0, str(WikiApiScript.parent))
        import wiki_api  # noqa: E402 (scripts/ is a folder of scripts, not a package)
        Cache[Declared] = wiki_api.CheckPromptVersions(Declared)
    return Cache[Declared]


def Gate(Draft_: Draft, HusniEntries: list[dict], CiteHusni: bool, PromptCache: dict[str, str | None]) -> str | None:
    """Run the offline gates on a draft, adding a Husni citation first when asked; return the reason to hold, or None."""
    Data = Draft_.Data
    Missing = [Name for Name in RequiredFields if not Data.get(Name)]
    if Missing:
        return "missing " + ", ".join(Missing)
    if re.search(r"\(magazine\)", Data["Title"], re.IGNORECASE):
        return 'title has "(magazine)" (common rules, section 2)'
    Problem = CheckPrompts(Data["Prompts"], PromptCache)
    if Problem:
        return Problem
    Data["Text"] = NormalizeMarkup(Data["Text"])
    if CiteHusni and HusniCitationTitle not in Data["Text"]:
        Index, Reason = FindHusniEntry(HusniEntries, Data)
        Citation = HusniCitation(HusniEntries[Index]) if Index is not None else None
        if Citation is None:
            return f"--cite-husni: {Reason or 'Husni entry has no edition or page'}"
        Text = AddCitationToLead(Data["Text"], Citation)
        if Text is None:
            return "--cite-husni: no opening paragraph starting with the bold title"
        Data["Text"] = NormalizeMarkup(Text)
    if not CitationPattern.search(Data["Text"]):
        return "no citations (cite the Husni entry, or rerun with --cite-husni)"
    Blocked = BlockedUrls(Data["Text"])
    if Blocked:
        return "cites blocked host(s): " + ", ".join(sorted({urllib.parse.urlsplit(Url).hostname or Url for Url in Blocked}))
    return None


def DropFreeYearDisambiguator(Data: dict, Environment: str) -> str:
    """Retitle "Name (1995)" at /name-1995 to plain "Name" at /name when no article holds /name yet.

    Common rules, section 2, allow a parenthetical only to separate two Magazedia subjects that share a name; drafting
    agents add a year to dodge namesakes the wiki does not have. Returns a note for the summary, or "" when unchanged.
    """
    Match = re.fullmatch(r"(.+?) \((\d{4})\)", Data["Title"])
    if Match is None or not Data["Slug"].endswith("-" + Match.group(2)):
        return ""
    PlainSlug = Data["Slug"].removesuffix("-" + Match.group(2))
    Status, _, _ = RunWikiApi(["request", Environment, "GET", f"api/article/{PlainSlug}"])
    if Status != 404:
        return ""
    Data["Title"], Data["Slug"] = Match.group(1), PlainSlug
    if Data.get("DisplayTitle") == Match.group(1):
        Data["DisplayTitle"] = ""
    return f'dropped "({Match.group(2)})": no other article is called {Match.group(1)}'


def SlugFromTitle(Title: str) -> str:
    """Build a slug by the common rules' slug section: lowercase; spaces, dashes and slashes become single hyphens;
    "&" is "and", "№" is "no", a decimal point between digits is a hyphen; accents are dropped; other punctuation goes."""
    Text = unicodedata.normalize("NFKD", Title.replace("&", " and ").replace("№", "no"))
    Text = "".join(Ch for Ch in Text if not unicodedata.combining(Ch)).lower()
    Text = re.sub(r"(?<=\d)\.(?=\d)", "-", Text)
    Text = re.sub(r"[\s/\-‐-―]+", "-", Text)
    Text = "".join(Ch for Ch in Text if Ch.isalnum() or Ch == "-")
    return re.sub(r"-{2,}", "-", Text).strip("-")


def FixAccentedSlug(Data: dict) -> str:
    """Replace the slug of a title with non-ASCII letters when it differs from the rule-built one.

    Drafting agents turn an accented letter into a hyphen (Bon Appétit at bon-app-tit, Más at m-s) instead of dropping
    the accent. Titles in plain ASCII are left alone. Returns a note for the summary, or "" when unchanged.
    """
    if Data["Title"].isascii():
        return ""
    Slug = SlugFromTitle(Data["Title"])
    if not Slug or Slug == Data["Slug"]:
        return ""
    Old, Data["Slug"] = Data["Slug"], Slug
    return f"slug {Old} -> {Slug}"


def Publish(Draft_: Draft, Environment: str) -> None:
    """Create the article unless its slug is taken, recording the outcome on the draft."""
    Data = Draft_.Data
    Note = "; ".join(Part for Part in (FixAccentedSlug(Data), DropFreeYearDisambiguator(Data, Environment)) if Part)
    Slug = Data["Slug"]
    Status, _, _ = RunWikiApi(["request", Environment, "GET", f"api/article/{Slug}"])
    if Status == 200:
        Draft_.Status, Draft_.Detail = "held", f"/{Slug} already exists on {Environment}"
        return
    with tempfile.NamedTemporaryFile("w", suffix=".md", encoding="utf-8", delete=False) as TempFile:
        TempFile.write(Data["Text"])
        TempPath = Path(TempFile.name)
    try:
        Args = ["request", Environment, "POST", f"api/article/{Slug}",
            "--form", f"Title={Data['Title']}", "--form", f"Type={Data.get('Type') or 'Article'}",
            "--form-file", f"Text={TempPath}",
            "--form", f"RevisionReason={Data.get('RevisionReason') or 'Create ' + Data['Title'] + ' article'}",
            "--prompts", Data["Prompts"]]
        if Data.get("DisplayTitle"):
            Args += ["--form", f"DisplayTitle={Data['DisplayTitle']}"]
        Status, Body, Error = RunWikiApi(Args)
    finally:
        TempPath.unlink(missing_ok=True)
    if Status is None or not 200 <= Status < 300:
        Draft_.Status, Draft_.Detail = "failed", f"status {Status}: {Body or Error}"[:300]
        return
    try:
        Warnings = json.loads(Body).get("Warnings") or []
    except json.JSONDecodeError:
        Warnings = []
    Draft_.Status, Draft_.Detail = "published", "; ".join(([Note] if Note else []) + Warnings)


def ProposeDomains(Domains: list[str], Reason: str, Environment: str) -> list[str]:
    """Propose each domain as trusted (common rules, section 11); return a line per domain with its outcome."""
    Lines = []
    for Domain in Domains:
        Domain = Domain.strip().lower().removeprefix("www.")
        if not Domain or BlockedHostPattern.search(Domain):
            continue
        with tempfile.NamedTemporaryFile("w", suffix=".json", encoding="utf-8", delete=False) as TempFile:
            json.dump({"Domain": Domain, "Reason": Reason}, TempFile, ensure_ascii=False)
            TempPath = Path(TempFile.name)
        try:
            Status, Body, _ = RunWikiApi(["request", Environment, "POST", "api/trusted-domains", "--json", str(TempPath)])
        finally:
            TempPath.unlink(missing_ok=True)
        Lines.append(f"{Domain}: " + ("proposed" if Status == 200 else "already trusted or proposed" if Status == 409
            else f"status {Status} {Body[:120]}"))
    return Lines


def LoadHusni() -> tuple[list[dict], bool]:
    """Read the Husni list and whether the working copy uses CRLF line endings, so a rewrite keeps its format."""
    Raw = HusniFile.read_bytes()
    return json.loads(Raw.decode("utf-8")), b"\r\n" in Raw


def SaveHusni(Entries: list[dict], Crlf: bool) -> None:
    """Write the Husni list in its own format: one-space indent, unescaped UTF-8, no trailing newline."""
    Bytes = json.dumps(Entries, indent=1, ensure_ascii=False).encode("utf-8")
    HusniFile.write_bytes(Bytes.replace(b"\n", b"\r\n") if Crlf else Bytes)


def Main() -> int:
    """Gate, publish and tidy the queue, then print one summary; exit 1 if any draft was held or failed."""
    Parser = argparse.ArgumentParser(description="Publish queued Magazedia articles from unpublished_articles/.")
    Parser.add_argument("files", nargs="*", help="specific JSON files (default: every unpublished_articles/*.json)")
    Parser.add_argument("--env", choices=["prod", "dev"], default="prod", help="target environment (default: prod)")
    Parser.add_argument("--dry-run", action="store_true", help="run the gates and report; send and change nothing")
    Parser.add_argument("--cite-husni", action="store_true", help="cite each draft's Husni entry in its opening paragraph")
    Parser.add_argument("--keep-files", action="store_true", help="keep each draft's file after it is published")
    Args = Parser.parse_args()

    Files = [Path(F) for F in Args.files] if Args.files else sorted(DefaultQueueDir.glob("*.json"))
    if not Files:
        print("No queued article JSON files found.")
        return 0
    HusniEntries, HusniCrlf = LoadHusni()
    PromptCache: dict[str, str | None] = {}
    Drafts = [Draft(File) for File in Files]
    for Draft_ in Drafts:
        try:
            Draft_.Data = json.loads(Draft_.File.read_text(encoding="utf-8-sig"))
        except (OSError, json.JSONDecodeError) as Error:
            Draft_.Status, Draft_.Detail = "held", f"unreadable: {Error}"
            continue
        Reason = Gate(Draft_, HusniEntries, Args.cite_husni, PromptCache)
        if Reason:
            Draft_.Status, Draft_.Detail = "held", Reason
        elif Args.dry_run:
            Draft_.Status = "ready"
        else:
            Publish(Draft_, Args.env)

    PruneIndexes: set[int] = set()
    PruneNotes, DomainLines = [], []
    for Draft_ in (D for D in Drafts if D.Status == "published"):
        if not Args.keep_files:
            Draft_.File.unlink()
        if Args.env != "prod":
            continue
        Index, Reason = FindHusniEntry(HusniEntries, Draft_.Data)
        if Index is None:
            PruneNotes.append(f"{Draft_.Data['Slug']}: {Reason}; remove it by hand if it is listed under another title")
        else:
            PruneIndexes.add(Index)
        DomainLines += ProposeDomains(Draft_.Data.get("DomainsToPropose") or [],
            f"Official site cited in the Magazedia article {Draft_.Data['Title']}", Args.env)
    if PruneIndexes:
        SaveHusni([Entry for Index, Entry in enumerate(HusniEntries) if Index not in PruneIndexes], HusniCrlf)

    for Label in ("published", "ready", "held", "failed"):
        Group = [D for D in Drafts if D.Status == Label]
        if Group:
            print(f"\n{Label.upper()} ({len(Group)})")
            for Draft_ in Group:
                Name = Draft_.Data.get("Slug") or Draft_.File.name
                print(f"  {Name}" + (f": {Draft_.Detail}" if Draft_.Detail else ""))
    if PruneIndexes or PruneNotes:
        print(f"\nHUSNI LIST: removed {len(PruneIndexes)} entr{'y' if len(PruneIndexes) == 1 else 'ies'}")
        for Note in PruneNotes:
            print(f"  {Note}")
    if DomainLines:
        print("\nTRUSTED DOMAINS")
        for Line in DomainLines:
            print(f"  {Line}")
    return 1 if any(D.Status in ("held", "failed") for D in Drafts) else 0


if __name__ == "__main__":
    raise SystemExit(Main())
