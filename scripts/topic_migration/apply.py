"""Moves articles onto the topic vocabulary (the home pills) through the wiki API, one article at a time.

Usage: python scripts/topic_migration/apply.py <dev|prod> <app.db copy> [--apply] [--limit N] [--only slug,slug]

The database copy decides which articles to visit and each publication's topics (articles.py). Each article's text is
read fresh from the API just before it is saved, and the change is computed from that text, so an edit made since the
copy was taken is kept. Without --apply it prints what would change and writes plan.tsv. Safe to run again: an article
already on topics is left alone.
"""
import json, os, sys, time
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import wiki_api
from articles import Load, TopicsFor, Directives, DirectiveLine, DirectiveIn, Slugify
from topic_map import Topics, Genres, KeepFacts

Environment, Db = sys.argv[1], sys.argv[2]
Apply = "--apply" in sys.argv
Limit = int(sys.argv[sys.argv.index("--limit") + 1]) if "--limit" in sys.argv else None
Only = set(sys.argv[sys.argv.index("--only") + 1].split(",")) if "--only" in sys.argv else None


def Transform(Text, WantedTopics):
	"""Returns (new text, added topic labels, removed genre labels) for one article's Markdown; text unchanged when
	nothing is to do. Genre directives become topics; every other category stays, in order, one per line."""
	Lines = Text.split("\n")
	Found = Directives(Text)
	Slugs = {Slug for _, _, Slug in Found}
	Removed = [(Label, Slug) for _, Label, Slug in Found if Slug in Genres]
	Wanted = list(WantedTopics)
	for _, Slug in Removed:
		for Topic in Genres[Slug]:
			if Topic not in Wanted: Wanted.append(Topic)
	Added = [t for t in Wanted if t not in Slugs]
	Facts = []
	for _, Slug in Removed:
		for Label, FactSlug in KeepFacts.get(Slug, []):
			if FactSlug not in Slugs and FactSlug not in [f for _, f in Facts]: Facts.append((Label, FactSlug))
	if not Removed and not Added and not Facts:
		return Text, [], []

	Kept = [(Label, Slug) for _, Label, Slug in Found if Slug not in Genres]
	Block = [f"{{{{Category {Topics[t]}}}}}" for t in Added]
	# Keep each surviving directive exactly as written (label and any explicit slug).
	for i in sorted({i for i, _, _ in Found}):
		for Match in DirectiveIn.finditer(Lines[i]):
			Slug = Match.group(2) or Slugify(Match.group(1))
			if Slug not in Genres: Block.append(Match.group(0))
	Block += [f"{{{{Category {Label}}}}}" for Label, _ in Facts]

	DirectiveRows = sorted({i for i, _, _ in Found})
	HasBar = any(Line.strip() == "{{Categories}}" for Line in Lines)
	if DirectiveRows:
		First = DirectiveRows[0]
		Rest = [Line for i, Line in enumerate(Lines) if i not in DirectiveRows]
		Insert = First - sum(1 for i in DirectiveRows if i < First)
		NewLines = Rest[:Insert] + Block + Rest[Insert:]
	elif HasBar:
		At = next(i for i, Line in enumerate(Lines) if Line.strip() == "{{Categories}}")
		NewLines = Lines[:At] + Block + Lines[At:]
	else:
		Body = Text.rstrip("\n")
		return Body + "\n\n" + "\n".join(Block + ["{{Categories}}"]) + "\n", [Topics[t] for t in Added], [l for l, _ in Removed]
	if not HasBar:
		Last = max(i for i, Line in enumerate(NewLines) if Line in Block)
		NewLines = NewLines[:Last + 1] + ["{{Categories}}"] + NewLines[Last + 1:]
	return "\n".join(NewLines), [Topics[t] for t in Added], [l for l, _ in Removed]


def Call(Method, Path_, Body=None):
	"""Sends one API request with the saved token for the environment; returns (status, parsed JSON or text)."""
	Token = wiki_api.TokenFile(Environment).read_text(encoding="ascii").strip()
	Headers = {"Authorization": f"Bearer {Token}", "Accept": "application/json"}
	Data = None
	if Body is not None:
		Data = json.dumps(Body).encode("utf-8")
		Headers["Content-Type"] = "application/json"
	for Attempt in range(4):
		Status, Text = wiki_api.Send(Environment, Method, "/" + Path_, Data, Headers)
		if Status not in (429, 502, 503, 504): break
		time.sleep(5 * (Attempt + 1))
	try:
		return Status, json.loads(Text)
	except ValueError:
		return Status, Text


def Reason(Added, Removed):
	"""The revision reason: which topics were added and which old genre categories they replace, or, when only old
	genre categories go, that the article's topics already cover them."""
	if not Added and Removed:
		return ("Topics from the home page list: remove " + ", ".join(Removed) + "; the topics already describe it")[:400]
	Text = "Topics from the home page list: add " + ", ".join(Added) if Added else "Topics from the home page list"
	if Removed: Text += "; replaces " + ", ".join(Removed)
	return Text[:400]


Articles = Load(Db)
TopicsOf, _ = TopicsFor(Articles)
def Main():
	"""Writes the plan and, with --apply, saves each change through the API."""
	Plan = []
	for Slug, Article in sorted(Articles.items()):
		if Only and Slug not in Only: continue
		New, Added, Removed = Transform(Article["text"], TopicsOf[Slug])
		if New != Article["text"]: Plan.append((Slug, Added, Removed))
	with open(f"plan-{Environment}.tsv", "w", encoding="utf-8") as File:
		for Slug, Added, Removed in Plan:
			File.write(f"{Slug}\t{', '.join(Added)}\t{', '.join(Removed)}\n")
	print(len(Plan), "articles to change of", len(Articles))
	if not Apply: return

	Done = Skipped = Failed = 0
	Log = open(f"apply-{Environment}.log", "a", encoding="utf-8")
	for Slug, _, _ in Plan[:Limit]:
		Status, Live = Call("GET", f"api/article/{Slug}")
		if Status != 200:
			Failed += 1; Log.write(f"GET {Slug} {Status} {Live}\n"); continue
		LiveText = Live["Text"].replace("\r\n", "\n")
		New, Added, Removed = Transform(LiveText, TopicsOf[Slug])
		if New == LiveText:
			Skipped += 1; continue
		Body = {"Title": Live["Title"], "DisplayTitle": Live["DisplayTitle"], "Type": Live["Type"], "Text": New,
			"RevisionReason": Reason(Added, Removed)}
		Status, Result = Call("PUT", f"api/article/{Slug}", Body)
		if Status == 200:
			Done += 1
			Warnings = Result.get("Warnings") if isinstance(Result, dict) else None
			Log.write(f"OK {Slug} +[{', '.join(Added)}] -[{', '.join(Removed)}]{' warnings: ' + json.dumps(Warnings) if Warnings else ''}\n")
		else:
			Failed += 1; Log.write(f"PUT {Slug} {Status} {Result}\n")
		Log.flush()
		if (Done + Failed) % 100 == 0: print(f"{Done} saved, {Skipped} already done, {Failed} failed", flush=True)
	print(f"{Done} saved, {Skipped} already done, {Failed} failed")


if __name__ == "__main__":
	Main()
