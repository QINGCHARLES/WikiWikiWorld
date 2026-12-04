"""Plan and apply the rename of Magazedia issue articles to the issue-title convention.

The convention and its parser live in scripts/issue_titles.py (issue prompt, section 2). This script finds every
issue article (an Eyebrow ending in ISSUE, or an Infobox PublicationIssue), works out its publication from the
infobox's Publication link, and proposes the new title, slug and display title.

    python scripts/normalize_issue_titles.py plan prod --out .local/issue-titles/plan.json
    python scripts/normalize_issue_titles.py report .local/issue-titles/plan.json --out .local/issue-titles/report.html
    python scripts/normalize_issue_titles.py apply dev .local/issue-titles/plan.json --only some-slug,other-slug
    python scripts/normalize_issue_titles.py apply prod .local/issue-titles/plan.json

`plan` reads every article listed in the site's sitemap.xml (or a saved dump with --cache), so it is read-only.
`apply` renames only entries marked "ready" (a change and no problems). For each it reads the live article again,
skips it if the title changed since the plan, and saves the new Title, DisplayTitle and slug with the text unchanged;
the old address then redirects. Cover file articles are not renamed: their slugs are used in image references, which
do not follow renames.
"""

from __future__ import annotations

import argparse
import html
import json
import re
import sys
import time
import unicodedata
import urllib.request
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import issue_titles  # noqa: E402
import wiki_api  # noqa: E402

# An issue article has an {{Eyebrow ...ISSUE}} line or an {{Infobox PublicationIssue}}; many stubs have only the
# infobox (the same test as scripts/cover_grid_worklist.py).
IssueMarkerRegex = re.compile(r"(?m)^\s*(?:\{\{Infobox PublicationIssue\b|\{\{Eyebrow\s+[A-Z]*ISSUE\s*\}\})")
RevisionReason = "Normalize issue title to the house convention (issue prompt 24, section 2)"


def Headers(Environment: str) -> dict[str, str]:
    """Return the bearer-token headers for an environment's saved token."""
    Token = wiki_api.TokenFile(Environment).read_text(encoding="ascii").strip()
    return {"Authorization": f"Bearer {Token}", "Accept": "application/json"}


def GetArticle(Environment: str, Slug: str) -> dict | None:
    """Read one article through the API; None when it does not exist."""
    Status, Text = wiki_api.Send(Environment, "GET", "/api/article/" + Slug, None, Headers(Environment))
    if Status == 404:
        return None
    if Status != 200:
        raise RuntimeError(f"GET {Slug}: {Status} {Text[:200]}")
    return json.loads(Text)


def ListSlugs(Environment: str) -> list[str]:
    """List every ordinary article slug in the site's sitemap.xml (no namespaced pages such as file: or wiki:)."""
    BaseUrl, HostHeader = wiki_api.ResolveTarget(Environment, None)
    Request = urllib.request.Request(BaseUrl + "/sitemap.xml", headers={"User-Agent": "WikiWikiWorld maintenance script",
                                                                        **({"Host": HostHeader} if HostHeader else {})})
    import ssl
    with urllib.request.urlopen(Request, context=ssl.create_default_context(), timeout=60) as Response:
        Xml = Response.read().decode("utf-8")
    Slugs = re.findall(r"<loc>https?://[^/<]+/([^<]+)</loc>", Xml)
    return [Slug for Slug in Slugs if Slug and ":" not in Slug]


def InfoboxValue(Text: str, Key: str) -> str | None:
    """Return a key's raw value from the first infobox that has it, or None."""
    Match = re.search(rf"(?m)^\s*{re.escape(Key)}\s*=\s*(.*?)\s*(?:\|#\||$)", Text)
    return Match.group(1).strip() if Match else None


def PlainText(Markdown: str) -> str:
    """Strip links, emphasis and directives from a short infobox value."""
    Text = re.sub(r"\{\{[^}]*\}\}", "", Markdown)
    Text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", Text)
    return re.sub(r"[*_]", "", Text).strip()


DesignationStartRegex = re.compile(
    r"(?:^|\n|\s[-–—·•|]\s|,\s|\s\()\s*(?=№|#|No\.|Nr\.|Issue\b|Vol\b|Vol\.|Volume\b|\d|"
    r"(?:January|February|March|April|May|June|July|August|September|October|November|December|Spring|Summer|"
    r"Autumn|Fall|Winter|Holiday|Christmas|Yearbook|Annual|Pre-)\b)", re.IGNORECASE)

LogoTokenRegex = re.compile(r"\[\[(?P<Name>[^\]|]+?)\|#\|[^\]]+?\]\]")


def ExistingLogoHead(Display: str | None) -> str | None:
    """Return the heading part of an issue's current display title when it carries a logo token, else None.

    The head is everything before the first designation (a number sign, a number, a month or a season) that starts a
    line or follows " - ", " — " or " (": '[[Esquire|#|esquire-logo]]\\nUK — June 2013' gives
    '[[Esquire|#|esquire-logo]]\\nUK'. Logo tokens are masked first so their file slugs are never cut.
    """
    if not Display or "[[" not in Display:
        return None
    Display = Display.replace("\r\n", "\n")
    Masked = re.sub(r"\[\[[^\]]*\]\]", lambda m: "X" * len(m.group()), Display)
    Match = DesignationStartRegex.search(Masked, 1)
    Head = Display[:Match.start()] if Match else Display
    Head = re.sub(r"[\s\-–—(]+$", "", Head)
    return Head if "[[" in Head else None


def Folded(Name: str) -> str:
    """Reduce a publication name to its letters and digits, without accents or case: "GQ (India)" is "gqindia"."""
    Plain = "".join(c for c in unicodedata.normalize("NFKD", Name) if not unicodedata.combining(c))
    return re.sub(r"[^0-9a-z]", "", Plain.lower())


def WithoutDisambiguator(Title: str) -> str:
    """Drop a "(magazine)"-style disambiguator, which the common rules forbid (section 2, "No disambiguators")."""
    return re.sub(r"\s*\((?:magazine|zine|journal|newsletter|publication)\)$", "", Title, flags=re.IGNORECASE)


def PlanPublications(Articles: dict[str, dict]) -> list[dict]:
    """Build one plan entry per publication article whose title carries a "(magazine)"-style disambiguator."""
    Entries: list[dict] = []
    Titles = {A["Title"] for A in Articles.values()}
    for Slug, Article in sorted(Articles.items()):
        Title = Article["Title"]
        NewTitle = WithoutDisambiguator(Title)
        if NewTitle == Title or IssueMarkerRegex.search(Article.get("Text") or ""):
            continue
        Display = Article.get("DisplayTitle")
        Entry = {"kind": "publication", "slug": Slug, "title": Title, "display": Display, "revisionId": Article.get("Id"),
                 "newTitle": NewTitle, "newSlug": issue_titles.Slugify(NewTitle),
                 "newDisplay": NewTitle if not Display or Display.replace("\r\n", "\n") == Title else Display,
                 "problems": [], "notes": ["drops a disambiguator (common rules, section 2)"]}
        if NewTitle in Titles:
            Entry["problems"].append(f"another article is already titled \"{NewTitle}\"")
        if Entry["newSlug"] != Slug and Entry["newSlug"] in Articles:
            Entry["problems"].append(f"new slug {Entry['newSlug']} already belongs to another article")
        Entry["status"] = "problem" if Entry["problems"] else "ready"
        Entries.append(Entry)
    return Entries


def PlanArticles(Articles: dict[str, dict]) -> list[dict]:
    """Build one plan entry per issue article, then one per publication article that drops a disambiguator."""
    Entries: list[dict] = []
    ByTitle = {A["Title"]: Slug for Slug, A in Articles.items() if not IssueMarkerRegex.search(A.get("Text") or "")}
    for Slug, Article in sorted(Articles.items()):
        Text = Article.get("Text") or ""
        if not IssueMarkerRegex.search(Text):
            continue
        Entry = {"slug": Slug, "title": Article["Title"], "display": Article.get("DisplayTitle"),
                 "revisionId": Article.get("Id"), "problems": [], "notes": []}
        Entries.append(Entry)

        # The publication comes from the infobox link, else from an article whose title is the title's publication
        # part, else from that part alone (a publication with no article yet).
        Title = Article["Title"]
        PublicationValue = InfoboxValue(Text, "Publication") or ""
        LinkMatch = re.search(r"\]\(/([^)\s#?]+)\)", PublicationValue)
        PublicationSlug = LinkMatch.group(1) if LinkMatch and LinkMatch.group(1) in Articles else None
        TitlePrefix = Title.split(" - ", 1)[0] if " - " in Title else re.sub(r"\s*\([^()]*\)\s*$", "", Title)
        if PublicationSlug is None and LinkMatch:
            Entry["notes"].append(f"infobox links /{LinkMatch.group(1)}, which is not an article")
        if PublicationSlug is None and TitlePrefix in ByTitle:
            PublicationSlug = ByTitle[TitlePrefix]
            Entry["notes"].append("publication found by title (the infobox does not link it)")
        if PublicationSlug is not None:
            Publication = Articles[PublicationSlug]
        else:
            Publication = {"Title": TitlePrefix, "DisplayTitle": None, "Text": ""}
            Entry["notes"].append(f"no publication article: kept \"{TitlePrefix}\" and assumed the northern hemisphere")
        CurrentPublicationTitle = Publication["Title"]
        PublicationTitle = WithoutDisambiguator(CurrentPublicationTitle)
        Country = PlainText(InfoboxValue(Publication.get("Text") or "", "Country") or "")
        Entry.update(publication=PublicationTitle, publicationSlug=PublicationSlug, country=Country)

        # The designation follows the publication's current title when the issue title starts with it as a whole
        # part ("GQ (UK) - May 2013", "GQ (UK) (May 2013)"); otherwise the title's own structure decides, so a
        # former name such as "Dazed & Confused" is replaced rather than read as part of the date.
        Rest = Title[len(CurrentPublicationTitle):] if Title.startswith(CurrentPublicationTitle) else None
        if Rest is not None and re.match(r"\s*(?:-\s|\(|$)", Rest):
            Designation = re.sub(r"^-\s+", "", Rest.strip())
        elif " - " in Title or re.search(r"\(([^()]*)\)\s*$", Title):
            # A different publication part may be a former name (Dazed & Confused) or a separate series or
            # supplement whose infobox links its parent (Les Hors-Série de L'Obs), so a person decides.
            Designation = Title.split(" - ", 1)[1] if " - " in Title else re.search(r"\(([^()]*)\)\s*$", Title).group(1)
            if Folded(TitlePrefix) in (Folded(PublicationTitle), Folded(CurrentPublicationTitle)):
                Entry["notes"].append(f"publication part \"{TitlePrefix}\" becomes \"{PublicationTitle}\" (same name, "
                                      f"styled as the publication article)")
            else:
                Entry["problems"].append(f"the title names the publication \"{TitlePrefix}\" but its publication "
                                         f"article is \"{PublicationTitle}\": a former name, or a separate series?")
        else:
            Entry["problems"].append(f"cannot separate the designation from the publication \"{PublicationTitle}\"")
            continue
        Entry["designation"] = Designation

        # A publication's hidden IssueNumbering (such as "Issue 01") keeps its printed running-number form.
        Numbering = PlainText(InfoboxValue(Publication.get("Text") or "", "IssueNumbering") or "") or None
        if Numbering and not issue_titles.NumberingRegex.match(Numbering):
            Entry["problems"].append(f"the publication's IssueNumbering \"{Numbering}\" is not a word and an example number")
            continue
        Entry["numbering"] = Numbering
        Printed = re.search(r"\b(Issue|Edition|Number|Volume)\s*#?\s*(0\d+)\b", Designation, re.IGNORECASE)
        if Printed and not Numbering:
            Entry["numberingCandidate"] = f"{Printed.group(1).capitalize()} {Printed.group(2)}"

        Result = issue_titles.NormalizeDesignation(Designation, Country, Numbering)
        Entry["problems"].extend(Result.Problems)
        if not Result.Parts:
            continue
        NewTitle = issue_titles.BuildTitle(PublicationTitle, Result.Parts)
        Entry["newTitle"] = NewTitle
        Entry["newSlug"] = issue_titles.Slugify(NewTitle)
        # Keep an existing issue logo. For text headings, use the publication's name and edition as text.
        Head = ExistingLogoHead(Article.get("DisplayTitle"))
        if Head is None:
            PublicationDisplayTitle = Publication.get("DisplayTitle") or CurrentPublicationTitle
            Head = LogoTokenRegex.sub(lambda Match: Match["Name"].strip(), PublicationDisplayTitle).strip()
            if Head == CurrentPublicationTitle:
                Head = PublicationTitle
        Entry["newDisplay"] = issue_titles.BuildDisplayTitle(PublicationTitle, Head, Result.Parts)

    # Two issues normalizing to one slug, or onto another existing article, need a person.
    Targets: dict[str, list[str]] = {}
    for Entry in Entries:
        if Entry.get("newSlug"):
            Targets.setdefault(Entry["newSlug"], []).append(Entry["slug"])
    for Entry in Entries:
        Target = Entry.get("newSlug")
        if not Target:
            continue
        if len(Targets[Target]) > 1:
            Entry["problems"].append(f"same new slug as {', '.join(s for s in Targets[Target] if s != Entry['slug'])}")
        if Target != Entry["slug"] and Target in Articles:
            Entry["problems"].append(f"new slug {Target} already belongs to another article")

    for Entry in Entries:
        Changed = Entry.get("newTitle") is not None and (Entry["newTitle"] != Entry["title"]
                                                        or Entry["newSlug"] != Entry["slug"]
                                                        or (Entry["newDisplay"] or "") != (Entry["display"] or "").replace("\r\n", "\n"))
        Entry["status"] = "problem" if Entry["problems"] else ("ready" if Changed else "unchanged")
        Entry["kind"] = "issue"
    return Entries + PlanPublications(Articles)


def CommandPlan(Arguments: argparse.Namespace) -> int:
    """Fetch the articles (or load a dump) and write the plan."""
    if Arguments.cache and Path(Arguments.cache).exists():
        Articles = {Slug: A for Slug, A in json.loads(Path(Arguments.cache).read_text(encoding="utf-8")).items()
                    if "_status" not in A}
    else:
        Articles = {}
        for Slug in ListSlugs(Arguments.environment):
            Article = GetArticle(Arguments.environment, Slug)
            if Article:
                Articles[Slug] = Article
            time.sleep(0.05)
        if Arguments.cache:
            Path(Arguments.cache).parent.mkdir(parents=True, exist_ok=True)
            Path(Arguments.cache).write_text(json.dumps(Articles, ensure_ascii=False), encoding="utf-8")
    Entries = PlanArticles(Articles)
    Out = Path(Arguments.out)
    Out.parent.mkdir(parents=True, exist_ok=True)
    Out.write_text(json.dumps(Entries, ensure_ascii=False, indent=1), encoding="utf-8")
    Counts: dict[str, int] = {}
    for Entry in Entries:
        Counts[Entry["status"]] = Counts.get(Entry["status"], 0) + 1
    print(f"{len(Articles)} articles, {len(Entries)} issues: {Counts}")
    return 0


def CommandReport(Arguments: argparse.Namespace) -> int:
    """Write a self-contained HTML page listing every planned change and every problem."""
    Entries = json.loads(Path(Arguments.plan).read_text(encoding="utf-8"))

    def Group(E: dict) -> str:
        if E["status"] != "problem":
            return ("publication" if E.get("kind") == "publication" else E["status"])
        if any("former name" in P for P in E["problems"]):
            return "former"
        if all("crosses New Year" in P for P in E["problems"]):
            return "season"
        return "unparsed"

    Groups = [
        ("former", "Former names and separate series",
         "The title names a different publication from the one its infobox links. Either it is a former name (the "
         "issue takes the publication article's current title) or it is a separate series or supplement that needs "
         "its own publication article. These stay as they are until you decide.", True),
        ("unparsed", "Designations the script could not settle",
         "Special-issue names, issue codes, foreign-language dates or numbering the rules do not cover. The suggested "
         "title, where there is one, is a starting point only.", True),
        ("season", "Seasons that cross New Year with one printed year",
         "Both years are needed when they can be established (from the cover, the publisher's listings, or the issues "
         "either side). These keep their current title until someone checks.", True),
        ("publication", "Publication titles that drop a disambiguator",
         "\"(magazine)\" breaks the common rules (section 2). These publication articles are renamed with the issues.", True),
        ("ready", "Ready to rename", "Title, slug and display title follow the convention; the old address redirects.", False),
        ("unchanged", "Already following the convention", "Nothing to do.", False),
    ]
    Grouped = {Key: sorted((E for E in Entries if Group(E) == Key), key=lambda E: (E.get("publication") or E["title"], E["title"]))
               for Key, *_ in Groups}

    def Cell(Value: str | None) -> str:
        return html.escape(Value or "").replace("\n", "<br>")

    def Row(E: dict) -> str:
        Notes = "".join(f"<li class=problem>{html.escape(P)}</li>" for P in E["problems"])
        Notes += "".join(f"<li>{html.escape(N)}</li>" for N in E["notes"])
        NewSlug = E.get("newSlug")
        return (f"<tr><td><a href=\"https://en.magazedia.com/{html.escape(E['slug'])}\">{Cell(E['title'])}</a><br><code>{Cell(E['slug'])}</code></td>"
                f"<td>{Cell(E.get('newTitle'))}<br><code>{Cell(NewSlug if NewSlug != E['slug'] else ('(slug unchanged)' if NewSlug else ''))}</code></td>"
                f"<td>{Cell(E.get('newDisplay'))}</td><td>{Cell(E.get('country'))}</td><td><ul>{Notes}</ul></td></tr>")

    # Publications whose issues print a zero-padded running number ("Issue 01") without an IssueNumbering override:
    # their issues become "№ 1" unless an editor sets the override first. Publications that have one are listed too.
    Candidates: dict[str, dict] = {}
    for E in Entries:
        if E.get("numbering") or E.get("numberingCandidate"):
            Item = Candidates.setdefault(E.get("publication") or "", {"slug": E.get("publicationSlug"), "set": E.get("numbering"),
                                                                       "forms": set(), "count": 0})
            Item["count"] += 1
            if E.get("numberingCandidate"):
                Item["forms"].add(E["numberingCandidate"])
    NumberingRows = "".join(
        f"<tr><td>{html.escape(Name)}</td><td>{Item['count']}</td>"
        f"<td>{html.escape(', '.join(sorted(Item['forms'])) or '')}</td>"
        f"<td>{html.escape(Item['set']) if Item['set'] else 'not set: issues become № N'}</td>"
        f"<td><code>{html.escape(Item['slug'] or '(no publication article)')}</code></td></tr>"
        for Name, Item in sorted(Candidates.items()))
    NumberingSection = (
        f"<details open><summary><h2>Printed issue numbering <span>{len(Candidates)}</span></h2></summary>"
        "<p>These publications print a zero-padded running number such as \"Issue 01\". A publication keeps that form "
        "in its issue titles only when an editor adds the hidden <code>IssueNumbering</code> field to its infobox "
        "(for example <code>IssueNumbering=Issue 01</code>); without it the issues become <code>№ 1</code>. Set it "
        "before the renames run, then make the plan again.</p><table><thead><tr><th>Publication</th><th>Issues</th>"
        f"<th>Printed form seen</th><th>IssueNumbering</th><th>Publication slug</th></tr></thead><tbody>{NumberingRows}"
        "</tbody></table></details>") if Candidates else ""

    Head = "<tr><th>Current title and slug</th><th>Proposed title and slug</th><th>Proposed display title</th><th>Country</th><th>Problems and notes</th></tr>"
    Sections = NumberingSection + "".join(
        f"<details{' open' if Open else ''}><summary><h2>{html.escape(Title)} <span>{len(Grouped[Key])}</span></h2></summary>"
        f"<p>{html.escape(Intro)}</p><table><thead>{Head}</thead><tbody>{''.join(Row(E) for E in Grouped[Key])}</tbody></table></details>"
        for Key, Title, Intro, Open in Groups if Grouped[Key])
    Issues = sum(1 for E in Entries if E.get("kind", "issue") == "issue")
    Review = sum(len(Grouped[K]) for K in ("former", "unparsed", "season"))
    Page = f"""<!doctype html><html lang=en><meta charset=utf-8><meta name=viewport content="width=device-width, initial-scale=1">
<title>Issue title rename: dry run</title>
<style>
:root{{color-scheme:light dark;font-family:system-ui,sans-serif;line-height:1.4}}
body{{margin:1.5rem;max-inline-size:120rem}}
summary{{cursor:pointer}}
summary h2{{display:inline;font-size:1.15rem}}
summary span{{font-weight:400;opacity:.7}}
details{{margin-block:1.25rem}}
table{{border-collapse:collapse;inline-size:100%;font-size:.88rem}}
th,td{{border-block-end:1px solid color-mix(in oklch,currentColor 18%,transparent);padding:.35rem .5rem;text-align:start;vertical-align:top}}
th{{position:sticky;inset-block-start:0;background:Canvas}}
code{{font-size:.78rem;opacity:.75}}
ul{{margin:0;padding-inline-start:1rem}}
li.problem{{color:light-dark(#a3141a,#ff8a8a)}}
</style>
<h1>Issue title rename: dry run</h1>
<p>{Issues} issue articles on en.magazedia.com: {len(Grouped['ready'])} ready to rename, {Review} for you to review,
{len(Grouped['unchanged'])} already following the convention; plus {len(Grouped['publication'])} publication titles that drop "(magazine)".
Nothing has been changed on the site. Cover file articles keep their names in this run, because image references use their slugs.</p>
{Sections}</html>"""
    Path(Arguments.out).write_text(Page, encoding="utf-8")
    print(f"wrote {Arguments.out}: " + ", ".join(f"{K} {len(V)}" for K, V in Grouped.items()))
    return 0


def CommandApply(Arguments: argparse.Namespace) -> int:
    """Rename the ready entries, rechecking each live article first."""
    Entries = json.loads(Path(Arguments.plan).read_text(encoding="utf-8"))
    Only = set(Arguments.only.split(",")) if Arguments.only else None
    Selected = [E for E in Entries if (Only is None or E["slug"] in Only) and E["status"] == "ready"]
    if Arguments.limit:
        Selected = Selected[:Arguments.limit]
    Log = open(Arguments.log, "a", encoding="utf-8") if Arguments.log else sys.stdout
    Done = Skipped = Failed = 0
    for E in Selected:
        Live = GetArticle(Arguments.environment, E["slug"])
        if Live is None or Live["Title"] != E["title"] or (Live.get("DisplayTitle") or "") != (E["display"] or ""):
            Skipped += 1
            print(f"SKIP {E['slug']}: changed or missing since the plan", file=Log)
            continue
        Body = {"CanonicalArticleId": Live["CanonicalArticleId"], "Title": E["newTitle"], "DisplayTitle": E["newDisplay"],
                "Type": Live["Type"], "CanonicalFileId": Live.get("CanonicalFileId"), "Text": Live["Text"],
                "RevisionReason": RevisionReason}
        if E["newSlug"] != E["slug"]:
            Body["NewUrlSlug"] = E["newSlug"]
        Status, Text = wiki_api.Send(Arguments.environment, "PUT", "/api/article/" + E["slug"],
                                     json.dumps(Body, ensure_ascii=False).encode("utf-8"),
                                     {**Headers(Arguments.environment), "Content-Type": "application/json"})
        if 200 <= Status < 300:
            Warnings = [W for W in json.loads(Text).get("Warnings", []) if W.startswith("Issue title")]
            Done += 1
            print(f"OK   {E['slug']} -> {E['newSlug']}" + (f" WARNINGS {Warnings}" if Warnings else ""), file=Log)
        else:
            Failed += 1
            print(f"FAIL {E['slug']}: {Status} {Text[:300]}", file=Log)
        Log.flush()
        time.sleep(0.1)
    print(f"{Done} renamed, {Skipped} skipped, {Failed} failed")
    return 1 if Failed else 0


def Main() -> int:
    """Command-line entry point."""
    sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Commands = Parser.add_subparsers(dest="command", required=True)
    Plan = Commands.add_parser("plan", help="read every article and write the rename plan")
    Plan.add_argument("environment", choices=["dev", "prod"])
    Plan.add_argument("--out", required=True)
    Plan.add_argument("--cache", help="JSON dump of articles to read instead of the API (written when missing)")
    Report = Commands.add_parser("report", help="write the plan as an HTML page")
    Report.add_argument("plan")
    Report.add_argument("--out", required=True)
    Apply = Commands.add_parser("apply", help="rename the ready entries")
    Apply.add_argument("environment", choices=["dev", "prod"])
    Apply.add_argument("plan")
    Apply.add_argument("--only", help="comma-separated current slugs to rename")
    Apply.add_argument("--limit", type=int)
    Apply.add_argument("--log")
    Arguments = Parser.parse_args()
    return {"plan": CommandPlan, "report": CommandReport, "apply": CommandApply}[Arguments.command](Arguments)


if __name__ == "__main__":
    sys.exit(Main())
