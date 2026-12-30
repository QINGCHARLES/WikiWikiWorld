"""Add downloads to every audited article that lacks one: check, squish, upload, record, box. Resumable.

Usage (run from a job folder holding one.csv; state.json is kept there): python -I <this file> run [limit] | upload | verify
The live token file is never swapped; record creation reads the Administrator token directly.

Retrying: never delete a row from state.json. A failed row keeps its Url and carries on from where it stopped.
A row marked Uploading with no Url means an upload may have reached NitroFlare without its reply arriving; it is
held rather than uploaded again. Find the file in the NitroFlare listing, then either add its Url to the row or
remove the Uploading mark, and rerun. See doc/nitroflare-quirks.md.
"""
import csv
import hashlib
import io
import json
import os
import re
import subprocess
import sys
import threading
import time
import urllib.request
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops

sys.path.insert(0, "E:/Source/WikiWikiWorld/scripts")
import wiki_api as W

sys.stdout.reconfigure(encoding="utf-8", errors="replace")

Scratch = Path.cwd()
Archive = Path("M:/Magazedia/Magazines (Sorted)")
Audit = Scratch / "one.csv"
Tokens = Path("E:/Source/WikiWikiWorld/.local/tokens")
StateFile = Scratch / "state.json"
Lock = threading.Lock()
Errors: list[str] = []
UploadOnly = "upload" in sys.argv[1:2]
Tiers = {"preview-grid batch map": 0, "identical cover file": 1, "same title": 2}


def Load() -> dict:
    """Return the saved progress."""
    return json.loads(StateFile.read_text(encoding="utf-8")) if StateFile.exists() else {}


State = Load()


def Save(Key: str, **Values) -> None:
    """Merge values into one row's progress and write it at once."""
    with Lock:
        State.setdefault(Key, {}).update(Values)
        Temporary = StateFile.with_suffix(".tmp")
        Temporary.write_text(json.dumps(State, ensure_ascii=False, indent=0), encoding="utf-8")
        Temporary.replace(StateFile)


def Api(Method: str, Path_: str, Body: dict | None = None, Administrator: bool = False) -> tuple[int, str]:
    """Call the live API, retrying reads. Writes are sent once."""
    Token = (Tokens / "prod.qingcharles.jwt.bak").read_text().strip() if Administrator else W.TokenFile("prod").read_text().strip()
    Headers = {"Authorization": "Bearer " + Token, "Accept": "application/json"}
    Data = None
    if Body is not None:
        Data = json.dumps(Body).encode()
        Headers["Content-Type"] = "application/json"
    for Attempt in range(5):
        try:
            Status, Reply = W.Send("prod", Method, Path_, Data, Headers)
            if Method != "GET" or Status < 500:
                return Status, Reply
        except (OSError, SystemExit):
            if Method != "GET" or Attempt == 4:
                raise
        time.sleep(20)
    return Status, Reply


def Article(Slug: str) -> dict | None:
    """Return the article's current revision, or None if there is none."""
    Status, Body = Api("GET", "/api/article/" + Slug)
    if Status == 404:
        return None
    assert Status == 200, f"article read {Status}"
    return json.loads(Body)


def Digest(FilePath: Path) -> str:
    """Return the file's SHA-256 as lowercase hex."""
    with FilePath.open("rb") as Stream:
        return hashlib.file_digest(Stream, "sha256").hexdigest()


def Vector(Picture: Image.Image) -> np.ndarray:
    """Reduce a cover to a normalised greyscale thumbnail after trimming its plain border."""
    Picture = Picture.convert("RGB")
    Box = ImageChops.difference(Picture, Image.new("RGB", Picture.size, Picture.getpixel((2, 2)))).point(
        lambda V: 255 if V > 20 else 0).getbbox()
    Values = np.asarray((Picture.crop(Box) if Box else Picture).convert("L").resize((24, 32)), dtype=float)
    Values -= Values.mean()
    return Values / (np.linalg.norm(Values) or 1)


def CoverScore(Source: Path, Slug: str, Number: int) -> float | None:
    """Correlate the PDF's first page with the article's cover image."""
    with urllib.request.urlopen("https://en.magazedia.com/" + Slug, timeout=90) as Response:
        Page = Response.read().decode("utf-8")
    Found = re.search(r'property="og:image" content="([^"]+)"', Page)
    if not Found:
        return None
    with urllib.request.urlopen(Found[1], timeout=90) as Response:
        Cover = Image.open(io.BytesIO(Response.read()))
        Cover.load()
    Prefix = Scratch / f"cover-{Number}"
    subprocess.run(["pdftoppm", "-f", "1", "-l", "1", "-r", "40", "-singlefile", "-png", str(Source), str(Prefix)],
                   check=True, capture_output=True, timeout=300)
    Rendered = Prefix.with_suffix(".png")
    with Image.open(Rendered) as First:
        Width, Height = First.size
        Target = Vector(Cover)
        # Print-ready scans carry crop marks and bleed around the page, so also compare inset crops.
        Score = max(float((Vector(First.crop((int(Width * M), int(Height * M), int(Width * (1 - M)), int(Height * (1 - M))))) * Target).sum())
                    for M in (0, 0.025, 0.05, 0.075))
    Rendered.unlink()
    return round(Score, 2)


Approved: set[str] = set(json.loads((Path(__file__).parent / "approved.json").read_text(encoding="utf-8"))) if (Path(__file__).parent / "approved.json").exists() else set()


def Identify(Row: dict, Source: Path, Slug: str, Number: int) -> str | None:
    """Return why the file cannot be trusted as this article's issue, or None if it can."""
    if Row["Local file"] in Approved:
        return None
    Tier = Tiers.get(Row["Matched by"], 3)
    if Tier == 0:
        Sheet = Article("pages-of-" + Slug)
        Found = Sheet and re.search(r"IssueThumbnailsData Hash=([0-9A-Fa-f]{64})", Sheet["Text"])
        if Found and Found[1].lower() == Digest(Source):
            return None
    elif Tier < 3 and not Row["Notes"]:
        return None
    Score = CoverScore(Source, Slug, Number)
    if Score is None:
        return "held: no cover to compare"
    return None if Score >= 0.65 else f"held: cover score {Score}"


def Curl(Arguments: list[str], Seconds: int) -> subprocess.CompletedProcess:
    """Run curl quietly, failing on HTTP errors."""
    return subprocess.run(["curl", "-s", "--fail", "--max-time", str(Seconds), *Arguments],
                          capture_output=True, timeout=Seconds + 60)


def Upload(Local: Path) -> str:
    """Send one file. Only a failure to connect is retried, so nothing is sent twice."""
    for Attempt in range(8):
        Found = Curl(["https://nitroflare.com/plugins/fileupload/getServer"], 60)
        if Found.returncode == 0:
            Server = re.sub(r"^http://", "https://", Found.stdout.decode().strip())
            assert re.match(r"https://([a-z0-9-]+\.)*nitroflare\.com(:\d+)?/", Server), Server
            # curl reads the account hash from its file, so it never appears on a command line or in output.
            Result = Curl(["-F", f"user=<{(Tokens / 'nitroflare-user-hash.txt').as_posix()}",
                           "-F", f"files=@\"{Local.as_posix()}\";type=application/pdf", Server], 3600)
            if Result.returncode != 7:
                break
        else:
            Result = Found
        time.sleep(20)
    assert Result.returncode == 0, f"upload curl {Result.returncode}"
    Reply = json.loads(Result.stdout.decode("utf-8"))["files"][0]
    assert Reply.get("url") and int(Reply["size"]) == Local.stat().st_size, f"upload reply {Reply.get('error')}"
    return Reply["url"]


def Blocked(Current: dict) -> str | None:
    """Return why the article must not receive a box."""
    Text = Current["Text"]
    if "{{DownloadsBox" in Text:
        return "skip: already has a box"
    if "{{Redirect" in Text:
        return "skip: redirect"
    if not re.search(r"^\{\{(CoverCarousel|Infobox)", Text, re.MULTILINE):
        return "held: no CoverCarousel or Infobox"
    return None


def AddBox(Slug: str, Sha: str) -> None:
    """Insert the box before the first CoverCarousel or Infobox of the current text."""
    Current = Article(Slug)
    if Sha in Current["Text"]:
        return
    assert not Blocked(Current), Blocked(Current)
    Newline = "\r\n" if "\r\n" in Current["Text"] else "\n"
    Plain = Current["Text"].replace("\r\n", "\n")
    Start = re.search(r"^\{\{(CoverCarousel|Infobox)", Plain, re.MULTILINE).start()
    Text = f"{Plain[:Start].rstrip(chr(10))}\n\n{{{{DownloadsBox {Sha}}}}}\n\n{Plain[Start:]}".lstrip("\n")
    (Scratch / "before").mkdir(exist_ok=True)
    (Scratch / "before" / f"{Slug}.json").write_text(json.dumps(Current, ensure_ascii=False), encoding="utf-8")
    Status, Reply = Api("PUT", "/api/article/" + Slug, {
        "Title": Current["Title"], "DisplayTitle": Current["DisplayTitle"], "Type": Current["Type"],
        "CanonicalFileId": Current["CanonicalFileId"], "Text": Text.replace("\n", Newline),
        "RevisionReason": "Add the downloads box"})
    assert Status == 200, f"save {Status}: {Reply[:200]}"


def One(Item: tuple[int, dict]) -> None:
    """Take one issue as far as it can go and record where it stopped."""
    Number, Row = Item
    Key = Row["Local file"]
    Slug = Row["Article URL"].rsplit("/", 1)[1]
    Source = Archive / Key
    Entry = State.get(Key, {})
    try:
        if not Source.is_file():
            Save(Key, Status="held: local file missing")
            return
        if "Url" not in Entry and Entry.get("Uploading"):
            Save(Key, Status="held: upload outcome unknown, check NitroFlare before retrying", Slug=Slug)
            print("held: upload outcome unknown |", Key, flush=True)
            return
        if "Url" not in Entry:
            Current = Article(Slug)
            Why = "held: article missing" if Current is None else Blocked(Current) or Identify(Row, Source, Slug, Number)
            if Why:
                Save(Key, Status=Why, Slug=Slug)
                print(Why, "|", Key, flush=True)
                return
            Run = subprocess.run(["pwsh", "-NoProfile", "-File", "E:/Scripts/SquishPdf.ps1", str(Source),
                                  "-InPlace", "-Workers", "4"], capture_output=True, timeout=3600)
            Sha, Size = Digest(Source), Source.stat().st_size
            with Lock:
                Twin = next((K for K, V in State.items() if V.get("Sha") == Sha and K != Key), None)
            if Twin:
                Save(Key, Status=f"held: same content as {Twin}", Slug=Slug)
                return
            Save(Key, Sha=Sha, Size=Size, Uploading=True)
            Url = Upload(Source)
            Save(Key, Uploading=False, Sha=Sha, Size=Size, Url=Url, Slug=Slug, Squish=Run.returncode)
            Entry = State[Key]
        if UploadOnly:
            Save(Key, Status="uploaded")
            print("uploaded |", Key, flush=True)
            return
        if "RecordId" not in Entry:
            Status, Body = Api("POST", "/api/downloads", {
                "HashSha256": Entry["Sha"], "Filename": Source.name, "OriginalFilename": Source.name,
                "MimeType": "application/pdf", "FileSizeBytes": Entry["Size"], "DownloadUrl": Entry["Url"],
                "CopyrightStatusId": 4, "DownloadUrlStatusId": 4, "UploadedByUserName": "Magzilla"}, Administrator=True)
            if Status == 400 and "already has this hash" in Body:
                Message = json.loads(Body)
                assert Source.name in str(Message), f"another file holds this hash: {Body[:200]}"
                Save(Key, RecordId=0)
            else:
                assert Status == 201, f"record {Status}: {Body[:200]}"
                Save(Key, RecordId=json.loads(Body)["Id"])
        AddBox(Slug, Entry["Sha"])
        Save(Key, Status="done")
        Errors.clear()
        print("done |", Key, flush=True)
    except (Exception, SystemExit) as Error:
        Save(Key, Status=f"failed: {type(Error).__name__}: {Error}"[:400], Slug=Slug)
        print("FAILED |", Key, str(Error)[:120], flush=True)
        if re.match(r"(record|save) 5\d\d", str(Error)):
            Errors.append(Key)
            if len(Errors) >= 6:
                print("STOPPED: the server is refusing writes", flush=True)
                os._exit(3)


def Run(Limit: int) -> None:
    """Process every outstanding row, most certain matches first."""
    Rows = list(csv.DictReader(Audit.open(encoding="utf-8-sig")))
    Rows.sort(key=lambda R: (Tiers.get(R["Matched by"], 3) if not R["Notes"] else 4, R["Folder"], R["Local file"]))
    Todo = [(N, R) for N, R in enumerate(Rows)
            if not State.get(R["Local file"], {}).get("Status", "").startswith(("done", "skip", "held"))][:Limit]
    print(len(Todo), "to do", flush=True)
    with ThreadPoolExecutor(3) as Executor:
        list(Executor.map(One, Todo))
    print("finished", Counter(V.get("Status", "").split(":")[0] for V in State.values()), flush=True)


def Verify() -> None:
    """Check each finished page links its file and NitroFlare reports it online at the uploaded size."""
    Done = {K: V for K, V in State.items() if V.get("Status") == "done"}
    Problems, Ids = [], {}

    def Page(Item: tuple[str, dict]) -> None:
        """Check one public page's download link."""
        Key, Entry = Item
        Expected = re.search(r"/view/([A-Z0-9]+)", Entry["Url"]).group(1)
        Ids[Expected] = Key
        try:
            with urllib.request.urlopen("https://en.magazedia.com/" + Entry["Slug"], timeout=120) as Response:
                Links = set(re.findall(r"https://nitroflare\.com/view/([A-Z0-9]+)", Response.read().decode("utf-8")))
            if Links != {Expected}:
                Problems.append((Key, "page links", sorted(Links)))
        except OSError as Error:
            Problems.append((Key, "page", str(Error)))

    with ThreadPoolExecutor(3) as Executor:
        list(Executor.map(Page, Done.items()))
    All, Files = list(Ids), {}
    for Start in range(0, len(All), 100):
        Result = Curl(["https://nitroflare.com/api/v2/getFileInfo?files=" + ",".join(All[Start:Start + 100])], 120)
        assert Result.returncode == 0, Result.returncode
        Files.update(json.loads(Result.stdout)["result"]["files"])
    for Id, Key in Ids.items():
        File = Files.get(Id)
        if not File or File.get("status") != "online" or int(File.get("size", 0)) != Done[Key]["Size"]:
            Problems.append((Key, "host", File))
    print("checked", len(Ids), "problems", len(Problems))
    for Problem in Problems:
        print(Problem)


if sys.argv[1] in ("run", "upload"):
    Run(int(sys.argv[2]) if len(sys.argv) > 2 else 100000)
else:
    Verify()
