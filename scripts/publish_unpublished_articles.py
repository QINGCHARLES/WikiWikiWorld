"""Publish queued JSON articles from unpublished_articles/ via scripts/wiki_api.py.

unpublished_articles/ is gitignored: drop drafted article JSON there, publish with --delete-on-success, and
remove the published titles from prompts/husni_magazines.json in the same change.

Usage:
  python scripts/publish_unpublished_articles.py --dry-run
  python scripts/publish_unpublished_articles.py --env prod
  python scripts/publish_unpublished_articles.py --env prod --delete-on-success
  python scripts/publish_unpublished_articles.py unpublished_articles/surface.json
"""

import argparse
import json
from pathlib import Path
import subprocess
import sys
import tempfile

RepositoryRoot = Path(__file__).resolve().parent.parent
WikiApiScript = RepositoryRoot / "scripts" / "wiki_api.py"
DefaultQueueDir = RepositoryRoot / "unpublished_articles"


def RunWikiApi(Args: list[str]) -> subprocess.CompletedProcess[str]:
    """Run scripts/wiki_api.py with the current Python interpreter and UTF-8 output."""
    return subprocess.run(
        [sys.executable, str(WikiApiScript), *Args],
        cwd=str(RepositoryRoot),
        capture_output=True,
        text=True,
        encoding="utf-8",
    )


def ParseStatus(Output: str) -> tuple[int | None, str]:
    """Parse wiki_api.py stdout where line 1 is the HTTP status code and the rest is the body."""
    Lines = Output.strip().splitlines()
    if not Lines:
        return None, ""
    try:
        return int(Lines[0].strip()), "\n".join(Lines[1:]).strip()
    except ValueError:
        return None, Output.strip()


def PublishFile(Path_: Path, Environment: str, DryRun: bool, DeleteOnSuccess: bool) -> bool:
    """Publish a single queued article JSON file. Returns True on success or dry-run."""
    Payload = json.loads(Path_.read_text(encoding="utf-8"))
    Slug = Payload["Slug"]
    Title = Payload["Title"]
    DisplayTitle = Payload.get("DisplayTitle", "")
    ArticleType = Payload.get("Type", "Article")
    RevisionReason = Payload.get("RevisionReason", f"Create {Title} article")
    Prompts = Payload.get("Prompts", "common=27,magazine=35")
    Text = Payload["Text"]

    if DryRun:
        print(f"[DRY RUN] Would POST api/article/{Slug} | Title={Title!r} | Prompts={Prompts} | {len(Text)} chars")
        return True

    Check = RunWikiApi(["request", Environment, "GET", f"api/article/{Slug}"])
    Status, _ = ParseStatus(Check.stdout)
    if Status == 200:
        print(f"[SKIP] {Slug}: article already exists on {Environment}.")
        return False

    with tempfile.NamedTemporaryFile("w", suffix=".md", encoding="utf-8", delete=False) as TempFile:
        TempFile.write(Text)
        TempPath = Path(TempFile.name)

    try:
        Args = [
            "request",
            Environment,
            "POST",
            f"api/article/{Slug}",
            "--form",
            f"Title={Title}",
            "--form",
            f"Type={ArticleType}",
            "--form-file",
            f"Text={TempPath}",
            "--form",
            f"RevisionReason={RevisionReason}",
            "--prompts",
            Prompts,
        ]
        if DisplayTitle:
            Args.extend(["--form", f"DisplayTitle={DisplayTitle}"])

        Result = RunWikiApi(Args)
    finally:
        TempPath.unlink(missing_ok=True)

    Status, Body = ParseStatus(Result.stdout)
    if Result.returncode != 0 or Status is None or not (200 <= Status < 300):
        print(f"[FAIL] {Slug}: status={Status} stdout={Body!r} stderr={Result.stderr.strip()!r}", file=sys.stderr)
        return False

    print(f"[OK] {Slug} ({Status}): {Body}")
    if DeleteOnSuccess:
        Path_.unlink()
        print(f"     Removed {Path_}")
    return True


def Main() -> int:
    Parser = argparse.ArgumentParser(description="Publish queued Magazedia articles from unpublished_articles/.")
    Parser.add_argument("files", nargs="*", help="Specific JSON files to publish (defaults to unpublished_articles/*.json)")
    Parser.add_argument("--env", choices=["prod", "dev"], default="prod", help="Target Magazedia environment")
    Parser.add_argument("--dry-run", action="store_true", help="Print what would be published without calling the API")
    Parser.add_argument("--delete-on-success", action="store_true", help="Delete each JSON file after a 2xx publish")
    Args = Parser.parse_args()

    Targets = [Path(F) for F in Args.files] if Args.files else sorted(DefaultQueueDir.glob("*.json"))
    if not Targets:
        print("No queued article JSON files found.")
        return 0

    Succeeded = 0
    Failed = 0
    for Target in Targets:
        if PublishFile(Target, Args.env, Args.dry_run, Args.delete_on_success):
            Succeeded += 1
        else:
            Failed += 1

    print(f"\nDone: {Succeeded} succeeded, {Failed} failed/skipped.")
    return 0 if Failed == 0 else 1


if __name__ == "__main__":
    raise SystemExit(Main())
