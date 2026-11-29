"""Compare the live wiki: help pages with seed_wiki_docs.py, and publish the ones that are merely behind.

  python scripts/check_wiki_docs.py prod             # read-only; needs no token
  python scripts/check_wiki_docs.py dev
  python scripts/check_wiki_docs.py prod --publish   # updates Behind pages with the saved wiki_api.py token

Covers the pages in seed_wiki_docs.ARTICLES on Magazedia in English. A page's title, display title and text are
compared, ignoring line-ending style and trailing newlines. Each page is reported as:

  Current         the live page matches this checkout.
  Behind          the live page matches an older committed version of the seed, so publishing loses nothing.
  Missing         the page does not exist on the site. Create it; --publish never does.
  Edited on site  the live page matches no version committed here: someone changed it on the wiki, or this checkout
                  is older than what was published. Merge by hand; --publish never overwrites it.

Exit status: 0 when every page is Current, 1 when any is Behind or Missing, 3 when any is Edited on site, and 2 when
the check or a publish could not be completed.
"""

import argparse
import ast
import difflib
from enum import Enum
import json
import subprocess
import sys
from typing import NamedTuple
import urllib.error

import wiki_api
from seed_wiki_docs import ARTICLES

SeedFile = "scripts/seed_wiki_docs.py"
# Pages whose seed text is read from a file, so their history is that file's history.
FileBackedPages = {"wiki:issue-credits": "doc/issue-credits.md"}
SourceFiles = [SeedFile, *FileBackedPages.values()]


class Page(NamedTuple):
    """The authored parts of a help page, as the seed or the site holds them."""

    Title: str
    DisplayTitle: str | None
    Text: str


class State(Enum):
    """How a live help page relates to the seed in this checkout."""

    Current = "Current"
    Behind = "Behind"
    Missing = "Missing"
    Edited = "Edited on site"


class CheckError(Exception):
    """A problem that stops the check or a publish from being completed."""


def MakePage(Title: str, DisplayTitle: str | None, Text: str) -> Page:
    """Build a comparable page, with LF line endings and no trailing newlines in its text."""
    return Page(Title, DisplayTitle, Text.replace("\r\n", "\n").replace("\r", "\n").rstrip("\n"))


def RunGit(*Arguments: str) -> subprocess.CompletedProcess:
    """Run a Git command in the repository and return the finished process, whatever its exit status."""
    return subprocess.run(["git", "-C", str(wiki_api.RepositoryRoot), *Arguments], capture_output=True, text=True,
                          encoding="utf-8", timeout=30)


def ReadGit(*Arguments: str) -> str:
    """Run a Git command that must succeed and return its output.

    Raises CheckError when Git reports a failure.
    """
    Result = RunGit(*Arguments)
    if Result.returncode != 0:
        raise CheckError(f"git {' '.join(Arguments)} failed: {Result.stderr.strip()}")
    return Result.stdout


def ReadCommittedPages() -> dict[str, dict[Page, str]]:
    """Map each slug to every version of its page committed in HEAD's history, with the newest commit holding each.

    The seed is parsed rather than executed. Raises CheckError when a page's text is not a literal and the page is not
    listed in FileBackedPages, because its history could not be followed and it would be misreported.
    """
    Versions: dict[str, dict[Page, str]] = {}
    for Commit in ReadGit("log", "--format=%h", "--", *SourceFiles).split():
        Seed = RunGit("show", f"{Commit}:{SeedFile}")
        if Seed.returncode != 0:
            continue
        for Node in ast.walk(ast.parse(Seed.stdout)):
            if not isinstance(Node, ast.Dict):
                continue
            Entry = {Key.value: Value for Key, Value in zip(Node.keys, Node.values) if isinstance(Key, ast.Constant)}
            if not {"slug", "title", "display_title", "text"} <= Entry.keys():
                continue
            Slug = ast.literal_eval(Entry["slug"])
            if Slug in FileBackedPages:
                File = RunGit("show", f"{Commit}:{FileBackedPages[Slug]}")
                if File.returncode != 0:
                    continue
                Text = File.stdout
            elif isinstance(Entry["text"], ast.Constant):
                Text = Entry["text"].value
            else:
                raise CheckError(f"{Slug} at {Commit} does not hold its text in the seed; add it to FileBackedPages.")
            Version = MakePage(ast.literal_eval(Entry["title"]), ast.literal_eval(Entry["display_title"]), Text)
            Versions.setdefault(Slug, {}).setdefault(Version, Commit)
    return Versions


def FetchLive(Environment: str, Slug: str) -> dict | None:
    """Return the current revision of a page from the site, or None when the page does not exist.

    Raises CheckError for any other response.
    """
    Status, Body = wiki_api.Send(Environment, "GET", f"/api/article/{Slug}", None, {"Accept": "application/json"},
                                 HostOverride=wiki_api.DefaultHosts[Environment])
    if Status == 404:
        return None
    if Status != 200:
        raise CheckError(f"Reading {Slug} failed: {Status} {Body}")
    return json.loads(Body)


def Classify(Seed: Page, Live: dict | None, Committed: dict[Page, str]) -> tuple[State, str]:
    """Decide a page's state and describe the live revision behind that decision."""
    if Live is None:
        return State.Missing, "not on the site"
    LivePage = MakePage(Live["Title"], Live["DisplayTitle"], Live["Text"])
    Revision = f"revision {Live['Id']}, {Live['DateCreated'][:10]}"
    if LivePage == Seed:
        return State.Current, Revision
    if LivePage in Committed:
        return State.Behind, f"{Revision}, matches the seed as of {Committed[LivePage]}"
    return State.Edited, Revision


def DescribeDifference(Seed: Page, Live: dict) -> str:
    """Return a unified diff from the live page to the seed page, covering both titles and the text."""
    def Lines(Value: Page) -> list[str]:
        """Lay a page out as lines for comparison."""
        return [f"Title: {Value.Title}", f"DisplayTitle: {Value.DisplayTitle}", "", *Value.Text.split("\n")]

    LivePage = MakePage(Live["Title"], Live["DisplayTitle"], Live["Text"])
    return "\n".join(difflib.unified_diff(Lines(LivePage), Lines(Seed), "live", "seed", lineterm="", n=2))


def ReadToken(Environment: str) -> str:
    """Return the saved token for an environment.

    Raises CheckError when there is no token or it has expired.
    """
    TokenPath = wiki_api.TokenFile(Environment)
    if not TokenPath.exists():
        raise CheckError(f"No {Environment} token. Run: python scripts/wiki_api.py token {Environment}")
    Token = TokenPath.read_text(encoding="ascii").strip()
    if "EXPIRED" in wiki_api.Describe(Token):
        raise CheckError(f"The {Environment} token has expired; get a new one.")
    return Token


def EnsureSourcesCommitted() -> None:
    """Refuse to continue while the seed or a file it reads has uncommitted changes.

    A later check recognises a published page as Behind only if the text it holds was committed. Raises CheckError
    naming the changed files.
    """
    Changed = ReadGit("status", "--porcelain", "--", *SourceFiles).strip()
    if Changed:
        raise CheckError(f"Commit these before publishing to production:\n{Changed}")


def Publish(Environment: str, Token: str, Slug: str, Seed: Page, Live: dict) -> None:
    """Save the seed page as a new revision of an existing page, then read it back.

    The page's identity, type and file are kept. Save warnings are printed. Raises CheckError when the save is refused
    or the page read back does not match the seed.
    """
    Commit = ReadGit("rev-parse", "--short", "HEAD").strip()
    Body = {
        "CanonicalArticleId": Live["CanonicalArticleId"],
        "Title": Seed.Title,
        "DisplayTitle": Seed.DisplayTitle,
        "Type": Live["Type"],
        "CanonicalFileId": Live["CanonicalFileId"],
        "Text": Seed.Text,
        "RevisionReason": f"Update help page from seed_wiki_docs.py ({Commit})",
    }
    Status, Text = wiki_api.Send(
        Environment, "PUT", f"/api/article/{Slug}", json.dumps(Body).encode(),
        {"Authorization": f"Bearer {Token}", "Content-Type": "application/json", "Accept": "application/json"},
        HostOverride=wiki_api.DefaultHosts[Environment])
    if Status != 200:
        raise CheckError(f"Publishing {Slug} failed: {Status} {Text}")
    print(f"{Slug}: published")
    for Warning in json.loads(Text).get("Warnings") or []:
        print(f"  Warning: {Warning}")
    Saved = FetchLive(Environment, Slug)
    if Saved is None or MakePage(Saved["Title"], Saved["DisplayTitle"], Saved["Text"]) != Seed:
        raise CheckError(f"{Slug} does not match the seed after publishing.")


def Check(Environment: str, ShouldPublish: bool) -> int:
    """Report every seeded help page's state, publish Behind pages when asked, and return the exit status."""
    Token = None
    if ShouldPublish:
        if Environment == "prod":
            EnsureSourcesCommitted()
        Token = ReadToken(Environment)
    Committed = ReadCommittedPages()
    States: list[State] = []
    for Article in ARTICLES:
        Slug = Article["slug"]
        Seed = MakePage(Article["title"], Article["display_title"], Article["text"])
        Live = FetchLive(Environment, Slug)
        PageState, Detail = Classify(Seed, Live, Committed.get(Slug, {}))
        print(f"{Slug}: {PageState.value} ({Detail})")
        if PageState is State.Edited:
            print(DescribeDifference(Seed, Live))
        if PageState is State.Behind and Token is not None:
            # Read again immediately before saving, so an edit made since the first read is not overwritten.
            Live = FetchLive(Environment, Slug)
            PageState, Detail = Classify(Seed, Live, Committed.get(Slug, {}))
            if PageState is State.Behind:
                Publish(Environment, Token, Slug, Seed, Live)
                PageState = State.Current
            else:
                print(f"{Slug}: changed while checking, now {PageState.value} ({Detail}); not published")
        States.append(PageState)
    print(f"\n{len(States)} pages: " + ", ".join(f"{States.count(Each)} {Each.value}" for Each in State))
    if State.Edited in States:
        return 3
    return 0 if all(Each is State.Current for Each in States) else 1


def Main() -> int:
    """Parse the command line and run the check."""
    # Page text is UTF-8; without this, Windows writes redirected output in the ANSI code page.
    sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Parser.add_argument("environment", choices=wiki_api.DefaultHosts)
    Parser.add_argument("--publish", action="store_true",
                        help="update Behind pages; on prod the seed must have no uncommitted changes")
    Arguments = Parser.parse_args()
    try:
        return Check(Arguments.environment, Arguments.publish)
    except (CheckError, urllib.error.URLError, TimeoutError, subprocess.TimeoutExpired) as Error:
        print(f"Check not completed: {Error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(Main())
