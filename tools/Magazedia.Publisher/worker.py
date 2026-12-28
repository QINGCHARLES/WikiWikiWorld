"""One typed MCP operation per process. All connections terminate on the isolated development site."""
import hashlib
import http.client
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time
from urllib.parse import quote

from PIL import Image

Root = Path(__file__).resolve().parents[2]
Home = Root / ".local" / "gemini-dev"
Sources = Home / "sources"
State = Home / "jobs"
State.mkdir(exist_ok=True)
sys.path.insert(0, str(Root / "scripts"))
os.environ["WIKI_API_DEV_PORT"] = "7138"
os.environ["WIKI_API_HOST"] = "en.magazedia.com.localhost"
import wiki_api as Wiki
import issue_titles as Titles

# TopicWarnings reads the development JWT by filename. Keep it off the ordinary CLI token cache.
Wiki.TokenDirectory = Home


class Hold(Exception):
    """Safe, actionable failure returned to the editor."""


def Check(Condition, Message):
    """Stop before a write when its preconditions no longer hold."""
    if not Condition:
        raise Hold(Message)


def Digest(Data):
    """Identify exact bytes for a saved receipt or approved scan."""
    return hashlib.sha256(Data).hexdigest()


def Fingerprint(File):
    """Stream the source without holding an issue in memory."""
    with File.open("rb") as Stream:
        return hashlib.file_digest(Stream, "sha256").hexdigest()


def Save(PathName, Value):
    """Commit intent before network writes, preserving the last complete file on interruption."""
    Temp = PathName.with_suffix(".tmp")
    with Temp.open("w", encoding="utf-8") as Stream:
        json.dump(Value, Stream, ensure_ascii=False)
        Stream.flush()
        os.fsync(Stream.fileno())
    Temp.replace(PathName)


def Read(PathName):
    """Load a complete receipt or an empty first-run state."""
    return json.loads(PathName.read_bytes()) if PathName.exists() else {}


def Request(PathName, Method="GET", Body=None, ContentType="application/json", Token=None):
    """Use loopback TLS only. Never follow redirects or use the operator's production token."""
    Headers = {"Host": "en.magazedia.com.localhost:7138", "Content-Type": ContentType}
    if Token:
        Headers["Authorization"] = "Bearer " + Token
    Connection = http.client.HTTPSConnection("localhost", 7138, timeout=45)
    try:
        Connection.request(Method, "/" + PathName, Body, Headers)
        Response = Connection.getresponse()
        return Response.status, Response.read()
    finally:
        Connection.close()


def Token():
    """Refresh only DevvyTheBot on the isolated instance, without altering the shared CLI token."""
    Cache = Wiki.TokenFile("dev")
    Value = Cache.read_text(encoding="ascii") if Cache.exists() else None
    if not Value or Wiki.ReadClaims(Value)["exp"] < time.time() + 120:
        Login = json.loads(Wiki.DevCredentialsFile.read_text(encoding="utf-8-sig"))
        Check(Login["UserName"] == "DevvyTheBot", "Unexpected development account.")
        Status, Raw = Request("api/auth/token", "POST", json.dumps({
            "Username": Login["UserName"], "Password": Login["Password"]}).encode())
        Check(Status == 200, f"Development login failed ({Status}).")
        Value = json.loads(Raw)["Token"]
        Temp = Cache.with_suffix(".tmp")
        Temp.write_text(Value, encoding="ascii")
        Temp.replace(Cache)
    Check(Wiki.ReadClaims(Value)[Wiki.NameClaim] == "DevvyTheBot", "Unexpected token identity.")
    return Value


def Api(PathName, Method="GET", Body=None, ContentType="application/json", Missing=False):
    """Distinguish confirmed absence, conflicts and unavailable results."""
    if Method != "GET":
        Check(not (Home / "STOP").exists(), "Development writes disabled.")
    Status, Raw = Request("api/" + PathName, Method, Body, ContentType, Token())
    if Status == 401:
        Wiki.TokenFile("dev").unlink(missing_ok=True)
        raise Hold("DevvyTheBot's grant was rejected. Read progress before retrying.")
    if Missing and Status == 404:
        return None
    if Status in (400, 409):
        raise Hold(f"HTTP {Status}: " + Raw.decode("utf-8")[:1000])
    Check(200 <= Status < 300, f"Development API HTTP {Status}. Check current state before retrying.")
    return json.loads(Raw) if Raw else {}


def Slug(Value):
    """Allow a single ordinary article slug, never a URL or special namespace."""
    Check(re.fullmatch(r"[\w-][\w.-]{0,199}", Value), "Supply a bare article slug.")
    return quote(Value, safe="")


def Scans():
    """Only regular PDF copies in the administrator-populated top-level inbox are selectable."""
    Check(not Sources.is_symlink() and not Sources.is_junction(), "Unexpected linked inbox.")
    return {Fingerprint(File): File for File in Sources.glob("*.pdf")
            if File.is_file() and not File.is_symlink() and not File.is_junction()}


def Prepare(A):
    """Render the approved PDF page and persist a digest-bound handle for the next call."""
    File = Scans().get(A["SourceId"])
    Check(File and 1 <= A["Page"] <= 5000 and 0 <= A["Alternate"] <= 50, "Invalid source or page.")
    Slug(A["IssueSlug"])
    Key = Digest(json.dumps(A, sort_keys=True).encode())
    ImageFile = State / (Key + ".jpg")
    subprocess.run([sys.executable, "-X", "utf8", str(Root / "scripts/extract_cover.py"),
                    str(File), str(ImageFile), "--page", str(A["Page"])],
                   check=True, capture_output=True, timeout=100)
    with Image.open(ImageFile) as Cover:
        Cover.load()
        Check(Cover.format == "JPEG", "Expected a JPEG.")
        Size = Cover.size
    Previous = Read(State / (Key + ".cover.json"))
    Receipt = dict(Previous, **A, CoverId=Key, Preview=str(ImageFile), Dimensions=Size,
                   Sha256=Fingerprint(ImageFile), FileSizeBytes=ImageFile.stat().st_size)
    Save(State / (Key + ".cover.json"), Receipt)
    return Receipt


def PublishCover(A):
    """Create a File article once and compare the original served image on every retry."""
    Key = A["CoverId"]
    Check(re.fullmatch("[0-9a-f]{64}", Key), "Invalid cover ID.")
    Record = State / (Key + ".cover.json")
    R = Read(Record)
    ImageFile = State / (Key + ".jpg")
    Check(R and R["SourceId"] in Scans() and R["Sha256"] == Fingerprint(ImageFile), "Prepare cover again.")
    N = R["Alternate"]
    Name = "cover-of-" + R["IssueSlug"] + (f"-alternate-no-{N}" if N else "")
    Title = "Cover of " + A["IssueTitle"] + (f" (Alternate №{N})" if N else "")
    Check(Titles.Slugify(A["IssueTitle"]) == R["IssueSlug"], "Title and prepared slug differ.")
    PathName = "article/" + Slug(Name)
    Existing = Api(PathName, Missing=True)
    if Existing is None:
        Fields = ["Title=" + Title, "Type=File", "Text=" + A["Description"],
                  "Source=Page from the issue's PDF", "RevisionReason=Upload issue cover"]
        Check(all("\r" not in Field and "\n" not in Field for Field in Fields), "Use single-line cover fields.")
        Body, Type = Wiki.BuildMultipart(Fields, ["File=" + str(ImageFile)])
        R.update(Intent=A, Slug=Name)
        Save(Record, R)
        R["Response"] = Api(PathName, "POST", Body, Type)
        Save(Record, R)
        Existing = Api(PathName)
    Check(Existing["Title"] == Title and Existing["Type"] == "File", "Cover slug collision.")
    Info = Api("file/" + Slug(Name))
    Url = Info["Url"]
    Check(Url and Url.startswith("/sitefiles/"), "Missing original image URL.")
    Status, Data = Request(Url[1:])
    Check(Status == 200 and Digest(Data) == R["Sha256"], "Different or unavailable cover. No replacement made.")
    R.update(Verified=True, Slug=Name)
    Save(Record, R)
    return dict(Slug=Name, Sha256=R["Sha256"], File=Info, Response=R.get("Response"))


def Validate(A):
    """Use the existing publishing client's prompt and encoding checks without mutating articles."""
    Versions = A["Versions"]
    Check(re.fullmatch(r"common=\d+,(issue=\d+|magazine=\d+(,brand=\d+)?)", Versions),
          "Declare the common and applicable prompt versions.")
    Problem = Wiki.CheckPromptVersions(Versions)
    Check(not Problem, Problem)
    for Pair in Versions.split(","):
        Guide, Version = Pair.split("=")
        Local = (Root / "prompts" / Wiki.PromptFiles[Guide]).read_text(encoding="utf-8")
        Check(f"\nVersion {Version}," in Local, "The local writing guide changed. Read it again.")
    Fields = ["Title=" + A["Title"], "Text=" + A["Text"]]
    Check(all(x.strip() for x in (A["Title"], A["Text"])), "Empty title or text.")
    PathName = "api/article/" + Slug(A["Slug"])
    for Rule in (Wiki.SplitApostropheProblem, Wiki.MojibakeProblem):
        Problem = Rule("POST", PathName, None, Fields)
        Check(not Problem, Problem)
    Token()
    return Wiki.TopicWarnings("dev", A["Text"], None)


def Matches(Current, Draft):
    """Compare editorial fields after the server's line-ending normalization."""
    return bool(Current and all(Current.get(k) == Draft.get(k) for k in
                                ("Title", "Text", "DisplayTitle", "Type", "CanonicalFileId")))


def Publish(A, Updating, Record):
    """Persist intent and reconcile earlier writes before issuing a conditional change."""
    PathName = "article/" + Slug(A["Slug"])
    Current = Api(PathName, Missing=True)
    Previous = Read(Record)
    if Previous.get("Input") == A and Matches(Current, Previous["Draft"]):
        return dict(RevisionId=Current["Id"], Reconciled=True, Response=Previous.get("Response"),
                    Review="Check warnings manually if the original response is missing.")
    if Updating:
        Check(Current and Current["Type"] == "Article" and Current["Id"] == A["ExpectedRevisionId"],
              "Missing or stale base revision. Read the latest revision and merge.")
        Draft = {k: Current.get(k) for k in ("Title", "Type", "CanonicalArticleId", "CanonicalFileId", "DisplayTitle")}
        Draft["ExpectedRevisionId"] = Current["Id"]
    else:
        Check(not Current, "Slug occupied. Read the existing article.")
        Draft = dict(Title=A["Title"], Type="Article", DisplayTitle=A.get("DisplayTitle") or None)
    Draft.update(Text=A["Text"].replace("\r\n", "\n").replace("\r", "\n"), RevisionReason=A["Reason"])
    Advice = Validate(dict(A, Title=Draft["Title"]))
    Check(A["Reason"].strip(), "A revision reason is required.")
    if ",issue=" in A["Versions"] and not Updating:
        Cover = "cover-of-" + A["Slug"]
        Check(Cover in Draft["Text"] and Api("file/" + Slug(Cover), Missing=True),
              "Verify and reference the front cover before creating the issue.")
    if Updating:
        Body, Type = json.dumps(Draft).encode(), "application/json"
    else:
        Body, Type = Wiki.BuildMultipart([f"{k}={v}" for k, v in Draft.items() if v is not None], [])
    Corrections = 0
    if Updating and Previous.get("RevisionId") == Current["Id"] and Previous.get("Response", {}).get("Warnings"):
        Corrections = Previous.get("Corrections", 0) + 1
        Check(Corrections <= 2, "Two warning corrections already attempted. Hold for editorial review.")
    Intent = dict(Input=A, Draft=Draft, Advice=Advice, Corrections=Corrections)
    if Previous:
        Save(State / (Digest(json.dumps(Previous).encode()) + ".previous.json"), Previous)
    Save(Record, Intent)
    Intent["Response"] = Api(PathName, "PUT" if Updating else "POST", Body, Type)
    Save(Record, Intent)
    Saved = Api(PathName)
    Check(Matches(Saved, Draft), "Saved content differs. Read current revision before further edits.")
    Intent["RevisionId"] = Saved["Id"]
    Save(Record, Intent)
    return dict(RevisionId=Saved["Id"], Response=Intent["Response"], Advice=Advice)


def Run(Action, A):
    """Route typed commands to fixed development operations only."""
    if Action == "list_sources":
        return [dict(SourceId=Key, File=File.name) for Key, File in Scans().items()]
    if Action == "view_pages":
        Key = A["SourceId"]
        Check(Key in Scans(), "Unapproved PDF.")
        Directory = State / Key
        Count = Read(Directory / "complete.json")
        Start, Length = A["FirstPage"], A["Count"]
        Check(Count and 1 <= Length <= 3 and 1 <= Start <= Count - Length + 1,
              "Render the issue first and request one to three in-range PDF pages.")
        Images = [Directory / "pages" / f"page-{Page:0{len(str(Count))}d}.jpg"
                  for Page in range(Start, Start + Length)]
        Check(all(f.is_file() and not f.is_symlink() and f.resolve() == f for f in Images),
              "Missing or linked review image.")
        return [str(f) for f in Images]
    if Action == "view_cover":
        Key = A["CoverId"]
        Check(re.fullmatch("[0-9a-f]{64}", Key), "Invalid cover ID.")
        Receipt = Read(State / (Key + ".cover.json"))
        File = State / (Key + ".jpg")
        Check(Receipt and Receipt["SourceId"] in Scans() and File.resolve() == File
              and File.is_file() and Fingerprint(File) == Receipt["Sha256"], "Prepare the cover again.")
        return [str(File)]
    if Action == "render_issue":
        File = Scans().get(A["SourceId"])
        Check(File, "Unapproved PDF.")
        Pages = State / A["SourceId"] / "pages"
        Pages.mkdir(parents=True, exist_ok=True)
        Info = subprocess.check_output(["pdfinfo", str(File)], timeout=15)
        Count = int(re.search(rb"(?m)^Pages:\s+(\d+)", Info).group(1))
        Expected = list(range(1, Count + 1))
        if not (Pages.parent / "complete.json").exists():
            subprocess.run(["pdftoppm", "-jpeg", "-jpegopt", "quality=85", "-scale-to", "2000",
                            str(File), str(Pages / "page")], check=True, timeout=150, capture_output=True)
        Numbers = sorted(int(f.stem.split("-")[1]) for f in Pages.glob("page-*.jpg"))
        Check(Expected == Numbers, "Incomplete page render. Hold this issue.")
        Save(Pages.parent / "complete.json", Count)
        return dict(Pages=str(Pages), PageCount=Count, First=min(f.name for f in Pages.glob("page-*.jpg")))
    if Action == "prepare_cover":
        return Prepare(A)
    if Action == "publish_cover":
        return PublishCover(A)
    if Action == "normalize_issue":
        Result = Titles.NormalizeDesignation(A["Designation"], A.get("Country"), A.get("Numbering"))
        Title = Titles.BuildTitle(A["Publication"], Result.Parts)
        return dict(Title=Title, Slug=Titles.Slugify(Title), Problems=Result.Problems,
                    DisplayTitle=Titles.BuildDisplayTitle(A["Publication"], A.get("Display"), Result.Parts))
    if Action == "get_writing_instructions":
        Name = dict(Wiki.PromptFiles, procedure="write-issue.md").get(A["Guide"])
        Check(Name, "Use common, issue, magazine, brand or procedure.")
        Text = (Root / "prompts" / Name).read_text(encoding="utf-8")
        Part = A["Part"]
        Parts = (len(Text) + 15999) // 16000
        Check(1 <= Part <= Parts, "Invalid prompt part.")
        return dict(Part=Part, Parts=Parts, Text=Text[(Part-1)*16000:Part*16000])
    if Action == "search_articles":
        return Api("search?Q=" + quote(A["Query"], safe=""))[:25]
    if Action == "list_trusted_domains":
        return Api("trusted-domains")
    if Action == "propose_domain":
        Domain = A["Domain"].lower()
        Known = Api("trusted-domains")
        if any(Domain == d or Domain.endswith("." + d) for d in Known["Trusted"]) or any(
                Row["Domain"] == Domain for Row in Known["MyProposals"]):
            return {"Skipped": "Already trusted or proposed."}
        return Api("trusted-domains", "POST", json.dumps(A).encode())
    Name = Slug(A["Slug"])
    Record = State / (Digest(Name.encode()) + ".article.json")
    if Action == "get_progress":
        return Read(Record)
    if Action == "get_history":
        return Api("article/" + Name + "/history")
    if Action in ("get_article", "get_file"):
        Result = Api(("file/" if Action == "get_file" else "article/") + Name, Missing=True)
        return Result if Result is not None else {"HttpStatus": 404}
    if Action == "validate_article":
        return dict(Advice=Validate(A))
    if Action in ("create_article", "update_article"):
        return Publish(A, Action == "update_article", Record)
    if Action == "verify_publication":
        Item = Api("article/" + Name)
        Status, Page = Request(Name)
        Check(Status == 200, f"Rendered page HTTP {Status}.")
        Intent = Read(Record)
        return dict(Html=Page.decode(), Status=dict(
            Url="https://en.magazedia.com.localhost:7138/" + Name, RevisionId=Item["Id"],
            MatchesDraft=Matches(Item, Intent["Draft"]) if Intent else None, Response=Intent.get("Response")))
    raise Hold("Unknown development operation.")


if __name__ == "__main__":
    try:
        print(json.dumps(Run(sys.argv[1], json.load(sys.stdin)), ensure_ascii=False))
    except Hold as Error:
        print(Error)
        sys.exit(2)
