"""Obtain and use WikiWikiWorld API tokens without putting them on the command line or in chat.

Tokens are saved under .local/tokens/ (Git-ignored) and are never printed.

  python scripts/wiki_api.py token dev                      # DevvyTheBot, from .local/DevvyTheBot.json
  python scripts/wiki_api.py token prod --user MaggieTheBot # asks YOU for the password; lasts 180 days (--days N)
  python scripts/wiki_api.py status prod
  python scripts/wiki_api.py request prod GET api/article/gq-hype
  python scripts/wiki_api.py request prod --host en.cinepedia.wiki GET api/article/the-matrix
  python scripts/wiki_api.py request dev --host en.cinepedia.wiki.localhost GET api/article/the-matrix
  python scripts/wiki_api.py request prod POST api/article/new-slug --form Title="New Title" --form Type=Article --form-file Text=article.md --form RevisionReason="Create article" --prompts common=6,magazine=26
  python scripts/wiki_api.py request prod PUT api/article/gq-hype --json body.json --prompts common=6,magazine=26

Creating or updating a Magazedia article needs --prompts with the prompt versions the text follows. The save is refused
unless they match the newest versions on main (checked after a fetch); --prompts skip is for saves that are not article
writing, such as category pages or mechanical repairs. An English Magazedia publication or issue save also prints topic
warnings (no topic, a retired genre category, an issue lacking its publication's topics); they are advice and the save
goes ahead. An update that cuts a large part of an article, or a save that adds research wording such as "the inspected
issues", is refused unless --override gives the reason (common prompt, sections 1 and 11). So is an issue article with a
page preview or a removed stub marker but little prose, or with a garbled contents list (issue prompt, section 1), and
a new or rewritten issue article with page numbers in the prose, no quotation, a masthead in its opening, the same
headings as a neighbouring issue, or an uncited contents list (issue prompt, sections 1, 4 and 6).
  python scripts/wiki_api.py request prod PUT api/article/old-slug --json body.json   # body with "NewUrlSlug": "new-slug" renames
  python scripts/wiki_api.py request prod PUT api/article/some-slug/lock --json lock.json   # {"AllowedRoles": ["VIP"], "Reason": "..."}
  python scripts/wiki_api.py request prod DELETE api/article/some-slug/lock                # unlocks
  python scripts/wiki_api.py request prod POST api/file/some-file-slug --file File=pic.webp --form Culture=en
"""

import argparse
import base64
from collections.abc import Callable
from datetime import datetime, timezone
import difflib
import getpass
import json
import mimetypes
import os
from pathlib import Path
import re
import ssl
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
import uuid

RepositoryRoot = Path(__file__).resolve().parent.parent
TokenDirectory = RepositoryRoot / ".local" / "tokens"
DevCredentialsFile = RepositoryRoot / ".local" / "DevvyTheBot.json"
# WIKI_API_DEV_PORT selects another local instance, such as the 7127 preview server.
DevPort = os.environ.get("WIKI_API_DEV_PORT", "7126")
DefaultHosts = {
    "dev": "en.magazedia.com.localhost",
    "prod": "en.magazedia.com",
}
NameClaim = "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"
# Windows' registry-backed MIME table often lacks these image types; the upload API checks the declared type.
mimetypes.add_type("image/webp", ".webp")
mimetypes.add_type("image/avif", ".avif")


def ResolveTarget(Environment: str, HostOverride: str | None) -> tuple[str, str | None]:
    """Return (BaseUrl, HostHeader) for the given environment and optional --host / WIKI_API_HOST override."""
    Host = (HostOverride or os.environ.get("WIKI_API_HOST") or DefaultHosts[Environment]).strip()
    if Environment == "dev":
        HostWithPort = Host if ":" in Host else f"{Host}:{DevPort}"
        # Connect via localhost so TLS validation succeeds with either the standard localhost cert
        # or the multi-SAN dev cert, and route to the target site/culture via the Host header.
        return f"https://localhost:{DevPort}", HostWithPort
    return f"https://{Host}", None


def Send(
    Environment: str,
    Method: str,
    Path_: str,
    Body: bytes | None,
    Headers: dict[str, str],
    HostOverride: str | None = None,
) -> tuple[int, str]:
    """Send one HTTPS request to an environment and return the status and response text, including error responses."""
    BaseUrl, HostHeader = ResolveTarget(Environment, HostOverride)
    if HostHeader is not None:
        Headers = {**Headers, "Host": HostHeader}
    # Percent-encode non-ASCII characters (as UTF-8) so Unicode slugs reach the server; ASCII, including existing
    # %-escapes and the query string, is sent exactly as given.
    Path_ = "".join(Character if Character.isascii() else urllib.parse.quote(Character) for Character in Path_)
    Request = urllib.request.Request(BaseUrl + Path_, data=Body, method=Method, headers=Headers)
    try:
        with urllib.request.urlopen(Request, context=ssl.create_default_context(), timeout=60) as Response:
            return Response.status, Response.read().decode("utf-8", "replace")
    except urllib.error.HTTPError as Error:
        return Error.code, Error.read().decode("utf-8", "replace")


def TokenFile(Environment: str) -> Path:
    """Return where the token for an environment is stored."""
    return TokenDirectory / f"{Environment}.jwt"


def ReadClaims(Token: str) -> dict:
    """Decode the JWT payload for display only; the server is what verifies the signature."""
    Payload = Token.split(".")[1]
    return json.loads(base64.urlsafe_b64decode(Payload + "=" * (-len(Payload) % 4)))


def Describe(Token: str) -> str:
    """Summarise who a token is for and when it expires, without revealing the token."""
    Claims = ReadClaims(Token)
    Expires = datetime.fromtimestamp(Claims["exp"], timezone.utc)
    State = "EXPIRED" if Expires <= datetime.now(timezone.utc) else "valid"
    return f"user {Claims.get(NameClaim, '?')}, expires {Expires:%Y-%m-%d %H:%M} UTC ({State})"


def GetToken(Environment: str, UserName: str | None, Days: int | None, HostOverride: str | None) -> int:
    """Exchange a username and password for a token and save it.

    Dev uses the DevvyTheBot test credentials file. Prod prompts the person at the
    keyboard for the password and refuses to read it from a pipe, so it can only be
    typed by a human in an interactive terminal. Days asks for a longer lifetime
    (the server allows up to 365); without it the server issues a 24-hour token.
    """
    BaseUrl, HostHeader = ResolveTarget(Environment, HostOverride)
    TargetLabel = HostHeader or BaseUrl
    if Environment == "dev":
        Credentials = json.loads(DevCredentialsFile.read_text(encoding="utf-8"))
        UserName, Password = Credentials["UserName"], Credentials["Password"]
    else:
        if not UserName:
            print("Pass --user for production.", file=sys.stderr)
            return 2
        if not sys.stdin.isatty():
            print("Production passwords must be typed interactively.", file=sys.stderr)
            return 2
        Password = getpass.getpass(f"Password for {UserName} on {TargetLabel}: ")

    Login = {"Username": UserName, "Password": Password}
    if Days is not None:
        Login["ExpiresInDays"] = Days
    Status, Text = Send(
        Environment,
        "POST",
        "/api/auth/token",
        json.dumps(Login).encode(),
        {"Content-Type": "application/json"},
        HostOverride=HostOverride,
    )
    if Status != 200:
        print(f"Token request failed: {Status} {Text}", file=sys.stderr)
        return 1

    Response = json.loads(Text)
    Token = Response.get("Token") or Response["token"]
    TokenDirectory.mkdir(parents=True, exist_ok=True)
    TokenFile(Environment).write_text(Token, encoding="ascii")
    print(f"Saved {TokenFile(Environment).relative_to(RepositoryRoot)}: {Describe(Token)}")
    return 0


def ShowStatus(Environment: str) -> int:
    """Report whether a saved token exists and when it expires."""
    if not TokenFile(Environment).exists():
        print(f"No {Environment} token. Run: python scripts/wiki_api.py token {Environment}")
        return 1
    print(Describe(TokenFile(Environment).read_text(encoding="ascii").strip()))
    return 0


def BuildMultipart(Fields: list[str], Files: list[str]) -> tuple[bytes, str]:
    """Encode KEY=VALUE form fields and FIELD=PATH file parts as multipart/form-data.

    Returns the body and its Content-Type header (which carries the boundary).
    """
    Boundary = f"----wiki-api-{uuid.uuid4().hex}"
    Parts: list[bytes] = []
    for Field in Fields:
        Name, Value = Field.split("=", 1)
        Parts.append(f'--{Boundary}\r\nContent-Disposition: form-data; name="{Name}"\r\n\r\n{Value}\r\n'.encode())
    for FilePart in Files:
        Name, FilePath = FilePart.split("=", 1)
        Upload = Path(FilePath)
        ContentType = mimetypes.guess_type(Upload.name)[0] or "application/octet-stream"
        Parts.append(f'--{Boundary}\r\nContent-Disposition: form-data; name="{Name}"; filename="{Upload.name}"\r\n'
                     f"Content-Type: {ContentType}\r\n\r\n".encode() + Upload.read_bytes() + b"\r\n")
    Parts.append(f"--{Boundary}--\r\n".encode())
    return b"".join(Parts), f"multipart/form-data; boundary={Boundary}"


def CallApi(
    Environment: str,
    Method: str,
    Path_: str,
    JsonFile: Path | None,
    Fields: list[str],
    Files: list[str],
    HostOverride: str | None,
) -> int:
    """Call an API path with the saved bearer token and print the status and response body.

    The body is either a JSON file or multipart form fields and files, not both.
    """
    if not TokenFile(Environment).exists():
        print(f"No {Environment} token. Run: python scripts/wiki_api.py token {Environment}", file=sys.stderr)
        return 1
    Token = TokenFile(Environment).read_text(encoding="ascii").strip()
    if ReadClaims(Token)["exp"] <= datetime.now(timezone.utc).timestamp():
        print(f"The {Environment} token has expired; get a new one.", file=sys.stderr)
        return 1

    # Accept "api/..." as well as "/api/...": Git Bash rewrites arguments starting with "/" into Windows paths.
    Path_ = "/" + Path_.lstrip("/")
    Headers = {"Authorization": f"Bearer {Token}", "Accept": "application/json"}
    Body = None
    if JsonFile is not None:
        Body = JsonFile.read_bytes()
        Headers["Content-Type"] = "application/json"
    elif Fields or Files:
        Body, Headers["Content-Type"] = BuildMultipart(Fields, Files)
    Status, Text = Send(Environment, Method.upper(), Path_, Body, Headers, HostOverride=HostOverride)
    print(Status)
    print(Text)
    return 0 if 200 <= Status < 300 else 1


PromptFiles = {
    "common": "magazedia-common.md",
    "magazine": "magazedia-magazine.md",
    "issue": "magazedia-issue.md",
    "brand": "magazedia-brand.md",
}


def ReadPromptVersion(Ref: str, FileName: str) -> int | None:
    """Return the version number in the header of prompts/FileName at a Git ref, or None if it cannot be read."""
    Result = subprocess.run(
        ["git", "-C", str(RepositoryRoot), "show", f"{Ref}:prompts/{FileName}"],
        capture_output=True, text=True, encoding="utf-8", timeout=30)
    Match = re.search(r"^Version (\d+),", Result.stdout, re.MULTILINE) if Result.returncode == 0 else None
    return int(Match.group(1)) if Match else None


def CurrentPromptVersions() -> dict[str, int]:
    """Return each prompt's newest version on main or origin/main, after fetching origin.

    Branch refs are shared by every worktree, so this sees the latest prompts even from an old worktree or checkout.
    """
    subprocess.run(["git", "-C", str(RepositoryRoot), "fetch", "-q", "origin", "main"], capture_output=True, timeout=60)
    Versions = {}
    for Name, FileName in PromptFiles.items():
        Found = [V for V in (ReadPromptVersion(Ref, FileName) for Ref in ("origin/main", "main")) if V is not None]
        if Found:
            Versions[Name] = max(Found)
    return Versions


def CheckPromptVersions(Declared: str | None) -> str | None:
    """Check the --prompts declaration for an article save; return an error message, or None when it may proceed.

    The writer declares the prompt versions it followed, such as "common=9,magazine=28", adding "brand=1" for a brand article. Saving is refused when any
    is older than the newest on main, so a draft written under superseded rules is rechecked before it is published.
    "skip" is for saves that are not article writing, such as category pages or mechanical repairs.
    """
    Reread = ("Read the current prompts (prompts/README.md; from a worktree, `git show origin/main:prompts/<file>`), "
              "recheck the draft against them, then pass the versions you followed.")
    if Declared is not None and Declared.strip().lower() == "skip":
        return None
    Current = CurrentPromptVersions()
    Common, Magazine = Current.get('common', 'N'), Current.get('magazine', 'N')
    Example = (f"common={Common},magazine={Magazine} (or common={Common},issue={Current.get('issue', 'N')}; "
               f"for a brand article common={Common},magazine={Magazine},brand={Current.get('brand', 'N')})")
    if Declared is None:
        return ("Saving a Magazedia article needs --prompts with the prompt versions the article follows, currently "
                f"--prompts {Example}; --prompts skip only for saves that are not article writing. " + Reread)
    Given = {}
    for Part in Declared.split(","):
        Name, _, Number = Part.strip().partition("=")
        if Name not in PromptFiles or not Number.isdigit():
            return f"Could not read --prompts {Declared!r}; write it as {Example}."
        Given[Name] = int(Number)
    if "common" not in Given or ("magazine" in Given) == ("issue" in Given) or ("brand" in Given and "magazine" not in Given):
        return f"--prompts needs common plus exactly one of magazine or issue, and brand only with magazine: {Example}."
    Stale = [f"{Name} {Given[Name]} (current {Current[Name]})" for Name in Given
             if Name in Current and Given[Name] != Current[Name]]
    if Stale:
        return "Prompt versions do not match main: " + ", ".join(Stale) + ". " + Reread
    return None


def IsArticleSave(Method: str, Path_: str, HostOverride: str | None) -> bool:
    """True for a create or update of a Magazedia article, the saves that must follow the current prompts."""
    Host = HostOverride or os.environ.get("WIKI_API_HOST") or "magazedia"
    return (Method.upper() in {"POST", "PUT"} and re.match(r"/?api/article/(?!.*/lock/?$)", Path_) is not None
            and "magazedia" in Host.lower())


def SplitApostropheProblem(Method: str, Path_: str, JsonPath: Path | None, Fields: list[str]) -> str | None:
    """Refuse a new or renamed slug that turns an apostrophe in the title into a hyphen; return an error message, or None.

    The slug rule (common prompt, section 2) drops apostrophes, so "Mary Beth's" becomes "mary-beths". A create
    (POST api/article/{slug} or api/file/{slug}) is checked against its Title form field; a rename (PUT with a JSON
    NewUrlSlug) against the JSON Title. Other saves keep their existing slug and are not checked.
    """
    Slug, Title = None, None
    if Method.upper() == "POST":
        Match = re.match(r"/?api/(?:article|file)/([^/?]+)$", Path_)
        Slug = urllib.parse.unquote(Match.group(1)) if Match else None
        Title = next((Field.split("=", 1)[1] for Field in Fields if Field.startswith("Title=")), None)
    elif Method.upper() == "PUT" and JsonPath is not None:
        Body = json.loads(JsonPath.read_text(encoding="utf-8-sig"))
        if isinstance(Body, dict):
            Slug, Title = Body.get("NewUrlSlug"), Body.get("Title")
    if not Slug or not Title:
        return None
    Slug = Slug.lower().removeprefix("file:")
    for Word in re.finditer(r"(\w+)['’ʼ](\w+)", Title):
        Split = f"{Word.group(1)}-{Word.group(2)}".lower()
        if re.search(rf"(?:^|-){re.escape(Split)}(?:-|$)", Slug):
            Joined = Slug.replace(Split, Split.replace("-", ""))
            return (f"The slug {Slug!r} splits {Word.group(0)!r} at its apostrophe. Slugs drop apostrophes rather than "
                    f"hyphenating them (common prompt, section 2): use {Joined!r}.")
    return None


NonAsciiRun = re.compile(r"[^\x00-\x7f]{2,}")


def MojibakeProblem(Method: str, Path_: str, JsonPath: Path | None, Fields: list[str]) -> str | None:
    """Refuse an article save whose title or text holds UTF-8 that was decoded in a legacy Windows code page.

    UTF-8 read through a console or tool in code page 437 (the Windows OEM default) or 1252 (ANSI) turns each
    non-ASCII character into two or three wrong ones: “ becomes ΓÇ£ or â€œ, é becomes ├⌐ or Ã©. A run of
    non-ASCII characters is flagged only when re-encoding it in one of those code pages gives valid UTF-8 that
    differs from it, which ordinary accented or Greek text never does. Returns the error message, or None.
    """
    if Method.upper() not in {"POST", "PUT"} or re.match(r"/?api/article/", Path_) is None:
        return None
    Body = json.loads(JsonPath.read_text(encoding="utf-8-sig")) if JsonPath is not None else None
    Values = ([Body.get("Title"), Body.get("Text")] if isinstance(Body, dict) else
              [Field.split("=", 1)[1] for Field in Fields if Field.startswith(("Title=", "Text="))])
    Examples: dict[str, str] = {}
    for Value in filter(None, Values):
        for Run in NonAsciiRun.finditer(Value):
            for CodePage in ("cp437", "cp1252"):
                try:
                    Repaired = Run.group(0).encode(CodePage).decode("utf-8")
                except UnicodeError:
                    continue
                if Repaired != Run.group(0):
                    Examples.setdefault(Run.group(0), Repaired)
                    break
    if not Examples:
        return None
    Shown = ", ".join(f"{Bad!r} should be {Good!r}" for Bad, Good in list(Examples.items())[:5])
    return (f"The text holds garbled characters ({Shown}): UTF-8 read in a Windows code page. Nothing was sent. "
            "Read and write files as UTF-8 (Python: open(..., encoding='utf-8'); pdftotext: write to a file with "
            "-enc UTF-8 and read that file, rather than capturing its console output in PowerShell), then rebuild "
            "the text from the source.")


def ClearedFieldProblem(
    Environment: str, Method: str, Path_: str, JsonPath: Path | None, HostOverride: str | None
) -> str | None:
    """Refuse an article update that would silently clear the current DisplayTitle or CanonicalFileId.

    A PUT replaces every field, so a body that leaves DisplayTitle out (or sends null) wipes the display title and
    with it any logo token such as [[Playboy|#|file:playboy-logo]]; leaving CanonicalFileId out detaches a File
    article from its image. The current revision is read first, and the save is refused when it has a value the
    body would drop. An empty "DisplayTitle" still clears the display title on purpose. Returns the message, or None.
    """
    if Method.upper() != "PUT" or JsonPath is None:
        return None
    Match = re.match(r"/?api/article/([^/?]+)$", Path_)
    if Match is None:
        return None
    Body = json.loads(JsonPath.read_text(encoding="utf-8-sig"))
    if not isinstance(Body, dict):
        return None
    Status, Text = Send(Environment, "GET", "/api/article/" + Match.group(1), None, {"Accept": "application/json"},
                        HostOverride=HostOverride)
    if Status != 200:
        return None
    Current = json.loads(Text)
    Dropped = [Name for Name in ("DisplayTitle", "CanonicalFileId") if Current.get(Name) and Body.get(Name) is None]
    if not Dropped:
        return None
    Shown = "; ".join(f"{Name} is {Current[Name]!r}" for Name in Dropped)
    return (f"The body leaves out {' and '.join(Dropped)}, which would clear the current value ({Shown}). "
            "Nothing was sent. A PUT replaces every field: copy them from a fresh GET of the article. "
            "To clear the display title on purpose, send \"DisplayTitle\": \"\".")


def SaveText(JsonPath: Path | None, Fields: list[str]) -> str | None:
    """Return the article text a save sends, from a JSON body's Text or a Text form field; None when there is none."""
    if JsonPath is not None:
        Body = json.loads(JsonPath.read_text(encoding="utf-8-sig"))
        return Body.get("Text") if isinstance(Body, dict) else None
    return next((Field.split("=", 1)[1] for Field in Fields if Field.startswith("Text=")), None)


def TopicWarnings(Environment: str, Text: str, HostOverride: str | None) -> list[str]:
    """Return advice about the topic categories of an English Magazedia publication or issue; empty when all is well.

    Advice only: the save always goes ahead, because a stub with little to go on may have no topic to give. Three
    checks, each ignoring fact, group and maintenance categories (years, countries, frequency, Vogue magazines):
    a retired genre category, named with its topics; a publication or issue with none of the topics; and an issue
    lacking topics its publication has (the publication is read through the API from the infobox's Publication link).
    The topic list and retired genres are scripts/topic_migration/topic_map.py, kept in step with the home pills.
    """
    Host = (HostOverride or os.environ.get("WIKI_API_HOST") or DefaultHosts[Environment]).lower()
    if not Host.startswith("en."):
        return []
    sys.path.insert(0, str(RepositoryRoot / "scripts" / "topic_migration"))
    from articles import Directives, Kind  # noqa: E402 (topic_migration is a script folder, not a package)
    from topic_map import Topics, Genres

    Text = Text.replace("\r\n", "\n")
    ArticleKind = Kind(Text)
    if ArticleKind == "other":
        return []
    Found = Directives(Text)
    Slugs = {Slug for _, _, Slug in Found}
    Have = [Slug for Slug in Slugs if Slug in Topics]
    Warnings = []
    for _, Label, Slug in Found:
        if Slug in Genres:
            Instead = " and ".join(Topics[Topic] for Topic in Genres[Slug])
            Warnings.append(f"{{{{Category {Label}}}}} is a retired genre category; "
                            + (f"use {Instead} instead." if Instead else "remove it (no topic matches it)."))

    Missing: list[str] = []
    Publication = re.search(r"(?m)^\s*Publication\s*=[^\n]*?\]\(/([^)\s#?]+)\)", Text) if ArticleKind == "issue" else None
    if Publication:
        Token = TokenFile(Environment).read_text(encoding="ascii").strip()
        Status, Body = Send(Environment, "GET", f"/api/article/{Publication.group(1)}",
                            None, {"Authorization": f"Bearer {Token}", "Accept": "application/json"}, HostOverride)
        if Status == 200:
            ParentTopics = [Slug for _, _, Slug in Directives(json.loads(Body)["Text"].replace("\r\n", "\n"))
                            if Slug in Topics]
            Missing = [Topics[Slug] for Slug in dict.fromkeys(ParentTopics) if Slug not in Slugs]
            if Missing:
                Warnings.append(f"The publication /{Publication.group(1)} has the topic(s) {', '.join(Missing)}, which "
                                "this issue lacks. An issue carries its publication's topics: add "
                                + " ".join(f"{{{{Category {Label}}}}}" for Label in Missing) + ".")
    if not Have and not Missing:
        Warnings.append(f"This {ArticleKind} has no topic category. Add one or more from the topic list (common prompt, "
                        "Topics) if the article gives enough to choose; otherwise leave it. The topics are: "
                        + ", ".join(Topics.values()) + ".")
    return Warnings


def CurrentArticle(Environment: str, Path_: str, HostOverride: str | None) -> dict | None:
    """Return the current revision of the article a save path names, or None when it cannot be read."""
    Match = re.match(r"/?api/article/([^/?]+)$", Path_)
    if Match is None:
        return None
    Status, Text = Send(Environment, "GET", "/api/article/" + Match.group(1), None, {"Accept": "application/json"},
                        HostOverride=HostOverride)
    return json.loads(Text) if Status == 200 else None


CitationBlock = re.compile(r"\{\{Citation\s(.*?)\}\}", re.DOTALL)
MaxCutFraction = 0.30
MinProseWords = 300
MinSources = 5
KeptBlocks = {"Timeline": "timeline", "IssueContents": "issue contents list", "HeaderImage": "header image"}


def Prose(Text: str) -> str:
    """Return article text without its {{...}} directives, innermost first so that nested ones go too."""
    Previous = None
    while Previous != Text:
        Previous, Text = Text, re.sub(r"\{\{(?:(?!\{\{|\}\}).)*\}\}", " ", Text, flags=re.DOTALL)
    return Text


def Sources(Text: str) -> set[str]:
    """Return the distinct sources an article cites, each known by its url, or by its title when it has none."""
    Found = set()
    for Block in CitationBlock.findall(Text):
        Key = re.search(r"\burl=(\S+)", Block) or re.search(r"\btitle=(.*?)\s*(?:\|#\||$)", Block, re.DOTALL)
        if Key:
            Found.add(Key.group(1))
    return Found


def CutProblem(Current: str, New: str) -> str | None:
    """Return a message when an update removes a large part of an article, or None.

    Checks the words of prose, the number of distinct sources, and whether a timeline, issue contents list or header
    image has gone. Short articles are exempt from the two counts, where a small edit is a large share.
    """
    Losses = []
    for Label, Before, After, Minimum in (
            ("words of prose", len(Prose(Current).split()), len(Prose(New).split()), MinProseWords),
            ("distinct sources", len(Sources(Current)), len(Sources(New)), MinSources)):
        if Before >= Minimum and After < Before * (1 - MaxCutFraction):
            Losses.append(f"{Label} fall from {Before} to {After}")
    Losses += [f"the {Label} is gone" for Name, Label in KeptBlocks.items()
               if re.search(rf"\{{\{{{Name}\b", Current) and not re.search(rf"\{{\{{{Name}\b", New)]
    if not Losses:
        return None
    return ("This update cuts a large part of the article: " + "; ".join(Losses) + ". Nothing was sent. Start from the "
            "current text and add to it or correct it (common prompt, section 11, \"Revising an existing article\"). "
            "If every cut has a reason, pass --override \"the reason\".")


# "examined issues" can be ordinary prose ("the magazine examined issues of race"), so those verbs need "the" or similar.
ResearchNouns = r"(?:issues?|volumes?|runs?|cop(?:y|ies)|scans?|pages?|numbers|editions?|covers|mastheads|previews|PDFs?)\b"
ResearchWording = re.compile(
    r"\binspected\s+(?:[^\s.;:!?]+\s+){0,4}?" + ResearchNouns
    + r"|\b(?:the|these|every|each|all)\s+(?:examined|consulted|viewed|supplied|sampled)\s+" + ResearchNouns
    + r"|\b(?:issues?|volumes?|copies|scans)\s+(?:inspected|consulted)\b"
    + r"|\b(?:issues|volumes|copies)\s+examined\s+from\b|\bthe\s+examined\s+run\b|\binspected\s+for\s+this\s+article\b"
    + r"|\b(?:masthead|scan)\s+sequence\b|\bcomplete\s+scan\s+of\s+the\s+issue\b|\bin\s+(?:the\s+complete|this)\s+scan\b"
    + r"|\b(?:the|this|these)\s+(?:[\w-]+\s+)?(?:scanned|digiti[sz]ed)\s+(?:cop(?:y|ies)|pages|issue)\b", re.IGNORECASE)


def ResearchWordingProblem(Current: str, New: str) -> str | None:
    """Return a message when a save adds wording about the writer's own reading of issues, or None.

    Phrases the current article already has are let through, so that a grid or category edit is not held up by them.
    """
    Known = {" ".join(Match.split()).lower() for Match in ResearchWording.findall(Prose(Current))}
    Added = [Match for Match in dict.fromkeys(" ".join(M.split()) for M in ResearchWording.findall(Prose(New)))
             if Match.lower() not in Known]
    if not Added:
        return None
    return ("The article describes your research: " + ", ".join(f"{Phrase!r}" for Phrase in Added) + ". Nothing was sent. "
            "State the fact with its dates or issue numbers instead (common prompt, section 1). If the words are "
            "genuinely part of the subject, such as a quotation, pass --override \"the reason\".")


MinIssueWords = 250
IssueInfobox = re.compile(r"\{\{Infobox\s+PublicationIssue\b")
# Marks of extracted text pasted in unread: gaps inside words, web addresses, a zero read as O (2O16), a lowercase start.
GarbledTitle = re.compile(r"\s{3,}|\.com\b|\d[A-Za-z]\d|^[a-z&]|^\W*$", re.MULTILINE)


def ProseWords(Text: str) -> int:
    """Return the number of words of prose, leaving out directives and headings."""
    return len(re.sub(r"^#.*$", "", Prose(Text), flags=re.MULTILINE).split())


def ContentsTitles(Text: str) -> list[str]:
    """Return the entry titles of an article's issue contents list, or an empty list when it has none."""
    Block = re.search(r"\{\{IssueContents\b(.*?)\n\}\}", Text, re.DOTALL)
    return re.findall(r"\bTitle=[ \t]*(.*?)[ \t]*(?=\|#\||\|~\||\n|$)", Block.group(1)) if Block else []


def BrokenMarkupProblem(Current: str, New: str) -> str | None:
    """Return a message when a save would show directive code to readers, or None.

    Catches a byte-order mark, which stops the first line's directive from being recognized, and a mistyped item
    separator such as "||~|", which makes a whole contents list or credits box appear as raw text. The API accepts both
    without a warning. A fault the current article already has is let through.
    """
    Problems = []
    if "\ufeff" in New and "\ufeff" not in Current:
        Problems.append("it contains a byte-order mark (U+FEFF); write the file with Python's encoding=\"utf-8\", not "
                        "\"utf-8-sig\" or PowerShell")
    BadSeparator = re.compile(r"\|\|[~#]\||\|[~#]\|\|")
    if BadSeparator.search(New) and not BadSeparator.search(Current):
        Problems.append("it has a doubled pipe in a separator, such as \"||~|\"; items are separated by |~| and properties by |#|")
    if not Problems:
        return None
    return ("Readers would see raw code in this article: " + "; and ".join(Problems) + ". Nothing was sent. Correct the file "
            "and save again.")


def UnwrittenIssueProblem(Current: str, New: str) -> str | None:
    """Return a message when a save publishes an issue article that nobody has really written, or None.

    Refuses a new or no-longer-stub issue article with too little prose, and a contents list of garbled extracted text.
    A fault the current article already has is let through, so that a category or navigation edit is not held up by it.
    A stub made from the cover alone has no page preview, so it can still be created; and a preview can be added to a
    stub that keeps its marker.
    """
    if not IssueInfobox.search(New):
        return None
    Problems = []
    Words = ProseWords(New)
    HadStub, HasStub = "{{Stub}}" in Current, "{{Stub}}" in New
    HadPreview, HasPreview = "{{IssuePages" in Current, "{{IssuePages" in New
    if Words < MinIssueWords:
        if HadStub and not HasStub:
            Problems.append(f"it removes {{{{Stub}}}} but has only {Words} words of prose")
        elif HasPreview and (not Current or (not HasStub and not HadPreview)):
            Problems.append(f"it has a page preview, so the whole issue was at hand, but only {Words} words of prose")
    Known, Titles = set(ContentsTitles(Current)), ContentsTitles(New)
    Garbled = [Title for Title in Titles if Title not in Known and GarbledTitle.search(Title)]
    if len(Garbled) >= 2 and len(Garbled) > len(Titles) * 0.1:
        Problems.append("its contents list looks like unread OCR: " + ", ".join(repr(Title) for Title in Garbled[:4]))
    if not Problems:
        return None
    return ("This issue article is not written yet: " + "; ".join(Problems) + ". Nothing was sent. View the pages and write "
            f"the article from them, at least {MinIssueWords} words of prose (issue prompt, section 1, \"Read the issue; do "
            "not generate the article\"). Do not pad it. Keep {{Stub}} on an existing stub until then. Pass --override \"the "
            "reason\" only when the user has agreed to this article being short, or the odd titles are printed that way.")


MaxPageReferences = 3
MinStaffInOpening = 3
MinSharedHeadings = 3
RewrittenBelow = 0.80
PageReference = re.compile(r"\bpp?\.\s*\d|\bpages?\s+\d", re.IGNORECASE)
# Five or more words, so that a quoted title or nickname does not count as quoting somebody.
QuotedSpeech = re.compile(r"[“\"„«](?:[^\s“”\"„«»]+\s+){4,}[^“”\"„«»]*[”\"“»]|[「『][^」』]{12,}[」』]")
StaffRole = re.compile(r"\beditor|\bpublisher\b|\bdesigner\b|\bstaff writer\b|\b(?:art|creative|design) director\b", re.IGNORECASE)


def IsRewritten(Current: str, New: str) -> bool:
    """Return whether a save writes an article's prose afresh, rather than making a small edit to it."""
    Before, After = Prose(Current).split(), Prose(New).split()
    return difflib.SequenceMatcher(None, Before, After, autojunk=False).ratio() < RewrittenBelow


def Headings(Text: str) -> set[str]:
    """Return an article's section headings in lower case."""
    return {Heading.strip().lower() for Heading in re.findall(r"^##[ \t]+(.+?)[ \t#]*$", Prose(Text), re.MULTILINE)}


def StaffNames(Text: str) -> set[str]:
    """Return the people an article's IssueCredits block credits with a masthead role such as editor or designer."""
    Block = re.search(r"\{\{IssueCredits\b(.*?)\}\}", Text, re.DOTALL)
    Names = set()
    for Item in Block.group(1).split("|~|") if Block else []:
        Fields = [Field.partition("=") for Field in Item.split("|#|")]
        if any(Key.strip().lower() == "role" and StaffRole.search(Value) for Key, _, Value in Fields):
            Names |= {re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", Value).strip(" *\n")
                      for Key, _, Value in Fields if Key.strip().lower() == "name"}
    return Names - {""}


def IssueStyleProblem(Current: str, New: str, FetchText: Callable[[str], str]) -> str | None:
    """Return a message when a new or rewritten issue article reads as a filled-in template, or None.

    Checks page references in the prose, quotations (in an article of full length), staff named in the first paragraph, headings shared with the
    issues in IssueNavigation, and a citation after the contents list. Stubs are exempt, since they are written without
    the issue at hand, and so are small edits to an article already published. FetchText returns the text of the article
    at a slug, or an empty string when there is none.
    """
    New, Current = New.replace("\r\n", "\n"), Current.replace("\r\n", "\n")
    if (not IssueInfobox.search(New) or "{{Stub}}" in New
            or ("{{Stub}}" not in Current and Current and not IsRewritten(Current, New))):
        return None
    Text = Prose(New)
    Problems = []
    References = len(PageReference.findall(Text))
    if References > MaxPageReferences:
        Problems.append(f"the prose has {References} page references; keep page numbers in the citations")
    if ProseWords(New) >= MinIssueWords and not QuotedSpeech.search(Text):
        Problems.append("nobody is quoted; quote what people in the issue say, copied exactly from the page")
    Opening = next((Paragraph for Paragraph in re.split(r"\n\s*\n", Text) if Paragraph.strip()), "")
    Staff = sorted(Name for Name in StaffNames(New) if Name in Opening)
    if len(Staff) >= MinStaffInOpening:
        Problems.append("the first paragraph lists staff (" + ", ".join(Staff) + "); leave them to IssueCredits")
    Contents = re.search(r"\{\{IssueContents\b.*?\}\}", New, re.DOTALL)
    if Contents and not New[Contents.end():].lstrip().startswith("{{Citation "):
        Problems.append("the contents list has no citation straight after it")
    Navigation = re.search(r"\{\{IssueNavigation\b(.*?)\}\}", New, re.DOTALL)
    Own = Headings(New)
    if Navigation and len(Own) >= MinSharedHeadings:
        for Slug in re.findall(r"\b(?:Previous|Next)\s*=\s*([^\s|}]+)", Navigation.group(1)):
            if Headings(FetchText(Slug)) == Own:
                Problems.append(f"its section headings are the same as those of {Slug}")
    if not Problems:
        return None
    return ("This issue article reads as a filled-in template: " + "; ".join(Problems) + ". Nothing was sent. Go back to the "
            "pages and rewrite it (issue prompt, section 4, and section 6, \"Write for a reader\"). Never invent a quotation "
            "to pass. If a point is wrong for this issue, such as a wordless issue with nothing to quote, pass --override "
            "\"the reason\".")


def Main() -> int:
    """Parse the subcommand and run it."""
    # Article text is UTF-8; without this, Windows writes redirected output in the ANSI code page.
    sys.stdout.reconfigure(encoding="utf-8")
    Parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    Parser.add_argument(
        "--host",
        help="target site/culture hostname (for example en.cinepedia.wiki or en.cinepedia.wiki.localhost; "
             "can also be set via WIKI_API_HOST)",
    )
    Commands = Parser.add_subparsers(dest="command", required=True)

    TokenCommand = Commands.add_parser("token", help="get and save a token")
    TokenCommand.add_argument("environment", choices=DefaultHosts)
    TokenCommand.add_argument("--user", help="account name (required for prod)")
    TokenCommand.add_argument("--days", type=int, help="token lifetime in days, 1-365 (default: 180 for prod, 1 for dev)")
    TokenCommand.add_argument("--host", dest="subcommand_host", help="override target hostname")

    StatusCommand = Commands.add_parser("status", help="show the saved token's user and expiry")
    StatusCommand.add_argument("environment", choices=DefaultHosts)

    RequestCommand = Commands.add_parser("request", help="call the API with the saved token")
    RequestCommand.add_argument("environment", choices=DefaultHosts)
    RequestCommand.add_argument("method")
    RequestCommand.add_argument("path", help="for example api/article/gq-hype")
    RequestCommand.add_argument("--host", dest="subcommand_host", help="override target hostname")
    Body = RequestCommand.add_mutually_exclusive_group()
    Body.add_argument("--json", type=Path, help="file holding the JSON request body")
    Body.add_argument("--form", action="append", default=[], metavar="KEY=VALUE", help="multipart form field (repeatable)")
    RequestCommand.add_argument("--file", action="append", default=[], metavar="FIELD=PATH", help="multipart file part (repeatable)")
    RequestCommand.add_argument(
        "--form-file", action="append", default=[], metavar="KEY=PATH",
        help="multipart form field whose value is the UTF-8 text of PATH, such as a whole article (repeatable)")
    RequestCommand.add_argument(
        "--prompts", metavar="common=N,magazine=N",
        help="prompt versions the article follows; required to create or update a Magazedia article, "
             "and refused unless they match the newest on main ('skip' for saves that are not article writing)")

    RequestCommand.add_argument(
        "--override", metavar="REASON",
        help="save despite the large-cut, research-wording, unwritten-issue and issue-style checks, giving the reason (also give it in the RevisionReason)")

    Arguments = Parser.parse_args()
    HostOverride = getattr(Arguments, "subcommand_host", None) or Arguments.host
    if Arguments.command == "token":
        Days = Arguments.days if Arguments.days is not None else (180 if Arguments.environment == "prod" else None)
        return GetToken(Arguments.environment, Arguments.user, Days, HostOverride)
    if Arguments.command == "status":
        return ShowStatus(Arguments.environment)
    if Arguments.json and (Arguments.file or Arguments.form_file):
        Parser.error("--json cannot be combined with --file or --form-file")
    if IsArticleSave(Arguments.method, Arguments.path, HostOverride):
        Problem = CheckPromptVersions(Arguments.prompts)
        if Problem:
            print(Problem, file=sys.stderr)
            return 2
    # Article text is far longer than a Windows command line allows, so it is read from a file.
    Fields = Arguments.form + [
        f"{Name}={Path(FilePath).read_text(encoding='utf-8')}"
        for Name, FilePath in (FormFile.split("=", 1) for FormFile in Arguments.form_file)
    ]
    for Problem in (SplitApostropheProblem(Arguments.method, Arguments.path, Arguments.json, Fields),
                    MojibakeProblem(Arguments.method, Arguments.path, Arguments.json, Fields),
                    ClearedFieldProblem(Arguments.environment, Arguments.method, Arguments.path, Arguments.json,
                                        HostOverride)):
        if Problem:
            print(Problem, file=sys.stderr)
            return 2
    if (IsArticleSave(Arguments.method, Arguments.path, HostOverride) and not (Arguments.override or "").strip()
            and (NewText := SaveText(Arguments.json, Fields)) is not None):
        Current = (CurrentArticle(Arguments.environment, Arguments.path, HostOverride)
                   if Arguments.method.upper() == "PUT" else None)
        # User profile pages are saved through the same endpoint but are not Magazedia articles.
        if "/@" not in urllib.parse.unquote(Arguments.path):
            CurrentText = (Current or {}).get("Text") or ""
            for Problem in (CutProblem(CurrentText, NewText), ResearchWordingProblem(CurrentText, NewText),
                            BrokenMarkupProblem(CurrentText, NewText),
                            UnwrittenIssueProblem(CurrentText, NewText),
                            IssueStyleProblem(CurrentText, NewText,
                                              lambda Slug: (CurrentArticle(Arguments.environment, f"api/article/{Slug}",
                                                                           HostOverride) or {}).get("Text") or "")):
                if Problem:
                    print(Problem, file=sys.stderr)
                    return 2
    if (IsArticleSave(Arguments.method, Arguments.path, HostOverride)
            and (Arguments.prompts or "").strip().lower() != "skip"
            and (Text := SaveText(Arguments.json, Fields)) is not None):
        for Warning in TopicWarnings(Arguments.environment, Text, HostOverride):
            print(f"Topic warning (the save still goes ahead): {Warning}", file=sys.stderr)
    return CallApi(
        Arguments.environment,
        Arguments.method,
        Arguments.path,
        Arguments.json,
        Fields,
        Arguments.file,
        HostOverride,
    )


if __name__ == "__main__":
    sys.exit(Main())
