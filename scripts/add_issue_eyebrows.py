"""Add the missing issue Eyebrow to Magazedia issue articles that have an infobox but no Eyebrow line.

Issue prompt section 8 ("Eyebrow and Subtitle") gives every issue article one Eyebrow matching its publication's
type: MAGAZINEISSUE, ZINEISSUE, JOURNALISSUE or NEWSLETTERISSUE. Many early stubs have an `{{Infobox
PublicationIssue}}` and no Eyebrow, so their pages show no "Magazine issue" label.

    python scripts/add_issue_eyebrows.py dev --slugs .local/issue-eyebrows/slugs.txt --only some-slug
    python scripts/add_issue_eyebrows.py prod --slugs .local/issue-eyebrows/slugs.txt --log .local/issue-eyebrows/apply.log

For each slug the script reads the live article and skips it unless it has an `{{Infobox PublicationIssue}}` and no
Eyebrow line. The Eyebrow is the publication article's ZINE, JOURNAL or NEWSLETTER type with ISSUE appended, else
MAGAZINEISSUE. It goes directly after a leading ShortDescription line, or at the top of the text followed by a blank
line (issue prompt, section 8: ShortDescription, then Eyebrow). Nothing else in the text changes. The article is read
once more just before saving and skipped if its revision changed.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import wiki_api  # noqa: E402

RevisionReason = "Add the missing issue Eyebrow (issue prompt 24, section 8)"
InfoboxRegex = re.compile(r"(?m)^\s*\{\{Infobox PublicationIssue\b")
EyebrowRegex = re.compile(r"(?m)^\s*\{\{Eyebrow\s+([^}]*)\}\}")
ShortDescriptionRegex = re.compile(r"\A(\s*\{\{ShortDescription [^\n]*\}\}[ \t]*\r?\n)")
PublicationLinkRegex = re.compile(r"(?m)^\s*Publication\s*=[^\n]*?\]\(/([^)\s#?]+)\)")
RedirectRegex = re.compile(r"\A\s*\{\{Redirect\s+/?([^}#\s|]+)")
OtherIssueTypes = {"ZINE", "JOURNAL", "NEWSLETTER"}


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


def IssueEyebrow(Environment: str, Text: str, Cache: dict[str, str]) -> str:
    """Return the issue Eyebrow for an issue's publication, following one redirect; MAGAZINEISSUE by default.

    Results are cached by publication slug, so each publication article is read once per run.
    """
    Match = PublicationLinkRegex.search(Text)
    if Match is None:
        return "MAGAZINEISSUE"
    Slug = Match.group(1)
    if Slug not in Cache:
        Publication = GetArticle(Environment, Slug)
        PublicationText = (Publication or {}).get("Text") or ""
        Redirect = RedirectRegex.match(PublicationText)
        if Redirect:
            PublicationText = (GetArticle(Environment, Redirect.group(1)) or {}).get("Text") or ""
        Type = EyebrowRegex.search(PublicationText)
        Value = Type.group(1).strip() if Type else ""
        Cache[Slug] = f"{Value}ISSUE" if Value in OtherIssueTypes else "MAGAZINEISSUE"
    return Cache[Slug]


def WithEyebrow(Text: str, Eyebrow: str) -> str:
    """Insert the Eyebrow line after a leading ShortDescription, or at the top followed by a blank line."""
    Line = f"{{{{Eyebrow {Eyebrow}}}}}"
    Newline = "\r\n" if "\r\n" in Text else "\n"
    Lead = ShortDescriptionRegex.match(Text)
    if Lead:
        return Text[:Lead.end()] + Line + Newline + Text[Lead.end():]
    return Line + Newline + Newline + Text.lstrip()


def Main() -> int:
    """Command-line entry point: add the Eyebrow to every listed issue that lacks one."""
    sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Parser.add_argument("environment", choices=["dev", "prod"])
    Parser.add_argument("--slugs", required=True, help="text file with one current issue slug per line")
    Parser.add_argument("--only", help="comma-separated slugs from the list to process")
    Parser.add_argument("--log")
    Arguments = Parser.parse_args()

    Slugs = [Line.strip() for Line in Path(Arguments.slugs).read_text(encoding="utf-8").splitlines() if Line.strip()]
    if Arguments.only:
        Only = set(Arguments.only.split(","))
        Slugs = [Slug for Slug in Slugs if Slug in Only]
    Log = open(Arguments.log, "a", encoding="utf-8") if Arguments.log else sys.stdout
    Cache: dict[str, str] = {}
    Done = Skipped = Failed = 0
    for Slug in Slugs:
        Live = GetArticle(Arguments.environment, Slug)
        Text = (Live or {}).get("Text") or ""
        if Live is None or not InfoboxRegex.search(Text) or EyebrowRegex.search(Text):
            Skipped += 1
            print(f"SKIP {Slug}: missing, not an issue, or already has an Eyebrow", file=Log)
            continue
        Eyebrow = IssueEyebrow(Arguments.environment, Text, Cache)
        Latest = GetArticle(Arguments.environment, Slug)
        if Latest is None or Latest.get("Id") != Live.get("Id"):
            Skipped += 1
            print(f"SKIP {Slug}: changed while reading", file=Log)
            continue
        Body = {"CanonicalArticleId": Live["CanonicalArticleId"], "Title": Live["Title"],
                "DisplayTitle": Live.get("DisplayTitle"), "Type": Live["Type"],
                "CanonicalFileId": Live.get("CanonicalFileId"), "Text": WithEyebrow(Text, Eyebrow),
                "RevisionReason": RevisionReason}
        Status, Response = wiki_api.Send(Arguments.environment, "PUT", "/api/article/" + Slug,
                                         json.dumps(Body, ensure_ascii=False).encode("utf-8"),
                                         {**Headers(Arguments.environment), "Content-Type": "application/json"})
        if 200 <= Status < 300:
            Done += 1
            print(f"OK   {Slug} {Eyebrow}", file=Log)
        else:
            Failed += 1
            print(f"FAIL {Slug}: {Status} {Response[:300]}", file=Log)
        Log.flush()
        time.sleep(0.1)
    print(f"{Done} updated, {Skipped} skipped, {Failed} failed")
    return 1 if Failed else 0


if __name__ == "__main__":
    sys.exit(Main())
