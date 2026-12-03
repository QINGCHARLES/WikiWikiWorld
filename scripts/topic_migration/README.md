# Topic migration (3 December 2026)

One-off scripts that moved every English Magazedia article onto the topic vocabulary: the 46 home page pills
(`IndexModel.Categories`), which the owner made the single list of subject categories on 3 December 2026. The
decisions are in [doc/categories-plan.md](../../doc/categories-plan.md) ("Topic decisions" and the Status section).
Kept for the record and for re-running on articles written later; nothing in the site uses these files.
`scripts/wiki_api.py` reads `topic_map.py` and `articles.py` for its topic warnings on bot saves, so keep `Topics` in
step with the home pills and add any newly retired genre to `Genres`.

| File | What it holds |
| --- | --- |
| `topic_map.py` | The topics (slug → label), the genre categories replaced by topics (`Genres`), country facts kept when a combined genre goes (`KeepFacts`), and publication groups whose members get topics (`Groups`) |
| `manual.json` | Topics chosen by hand for each publication that had no genre category, from its short description (slug → topic slugs) |
| `articles.py` | Reads articles from a database copy, finds category directives (several may share a line), classifies publications and issues, finds an issue's publication, and works out each article's topics |
| `stats.py` | Dry run: checks the derived slugs against the site's membership index, counts coverage, and writes `todo.tsv` with publications still lacking topics |
| `apply.py` | Writes `plan-<env>.tsv`; with `--apply`, rereads each article from the API and saves the change with a revision reason |

Second pass the same afternoon, by the owner's decisions: seven subject-like genres with no matching topic
(*Lifestyle magazines*, *Magazines*, *Pop culture*, *Cultural*, *Entertainment*, *Enthusiast*, *City and regional*) map
to no topics in `Genres`, so they are simply removed (every member already had topics); *Digital*, *Online*, *Video* and
*Fictional magazines* stay as facts about the kind of publication. The 30 issues whose publication was not found, and
*Sugar Ape*, have their topics in `manual.json`.

## What a change does

- Each genre category (`{{Category Fashion magazines}}`) is removed and its topics added (`{{Category Fashion & Beauty}}`).
- Topics from `Groups`, `manual.json` and, for an issue, its publication are added if missing.
- Every other category stays exactly as written, one per line, after the topics, at the place the first category was.
  An article with no categories gets the topics and a `{{Categories}}` bar at the end.
- The change is computed from the text the API returns just before saving, so edits made after the database copy are
  kept. Running it again changes nothing.

## Running it

Use a read-only copy of the database (on production, `sqlite3 -readonly /opt/wiki/data/app.db ".backup …"`, then copy it
down), a token from `python scripts/wiki_api.py token dev|prod`, and run from a scratch directory:

```powershell
python E:\Source\WikiWikiWorld\scripts\topic_migration\stats.py C:\path\to\app.db
python E:\Source\WikiWikiWorld\scripts\topic_migration\apply.py prod C:\path\to\app.db
python E:\Source\WikiWikiWorld\scripts\topic_migration\apply.py prod C:\path\to\app.db --apply
```

`apply-<env>.log` records each save and any save warnings the API returned (most are older warnings about the article,
not about categories).
