"""Reads English Magazedia articles from a database copy and works out each one's topics.

Shared by plan.py (dry run and plan) and apply.py (edits through the API). Read-only on the database.
"""
import json, os, re, sqlite3, unicodedata
from topic_map import Topics, Genres, Groups

Here = os.path.dirname(os.path.abspath(__file__))
OneDirective = r"\{\{Category\s+([^{}|]+?)\s*(?:\|#\|\s*([^{}|]+?)\s*)?\}\}"
DirectiveLine = re.compile(r"^(?:\s*" + OneDirective + r")+\s*$")
DirectiveIn = re.compile(OneDirective)


def Slugify(Label):
	"""Derives a category slug from a label the way the site does (Django-style slugify: NFKC, lowercase, drop punctuation)."""
	Text = unicodedata.normalize("NFKC", Label).lower()
	Text = "".join(c for c in Text if c.isalnum() or c in " _-" or unicodedata.category(c).startswith("M") or c.isspace())
	return re.sub(r"[-\s]+", "-", Text).strip("-_")


def Directives(Text):
	"""Returns (line index, label, slug) for each category directive on a line made only of category directives."""
	Found = []
	for i, Line in enumerate(Text.split("\n")):
		if DirectiveLine.match(Line):
			for Match in DirectiveIn.finditer(Line):
				Found.append((i, Match.group(1), Match.group(2) or Slugify(Match.group(1))))
	return Found


def Kind(Text):
	"""Classifies an article as 'publication', 'issue' or 'other' from its eyebrow or infobox."""
	Match = re.search(r"\{\{Eyebrow\s+([^}|]+)", Text)
	if Match:
		Value = Match.group(1).strip().upper().replace(" ", "")
		if Value.endswith("ISSUE"): return "issue"
		if Value in ("MAGAZINE", "ZINE", "JOURNAL", "NEWSLETTER"): return "publication"
		return "other"
	if re.search(r"\{\{Infobox\s+PublicationIssue\b", Text): return "issue"
	if re.search(r"\{\{Infobox\s+Publication\b", Text): return "publication"
	return "other"


def ShortDescription(Text):
	Match = re.search(r"\{\{ShortDescription\s+([^}]*)\}\}", Text)
	return Match.group(1).strip() if Match else ""


def Load(Db):
	"""Loads current English Magazedia articles: slug -> dict(title, text, kind, short, cats)."""
	Connection = sqlite3.connect(f"file:{Db}?mode=ro", uri=True)
	Rows = Connection.execute("""select UrlSlug, Title, Text from ArticleRevisions
		where IsCurrent = 1 and DateDeleted is null and SiteId = 1 and Culture = 'en' and Type = 0""").fetchall()
	Articles = {}
	for Slug, Title, Text in Rows:
		Text = Text.replace("\r\n", "\n")
		Articles[Slug] = {"title": Title, "text": Text, "kind": Kind(Text), "short": ShortDescription(Text),
			"cats": [d[2] for d in Directives(Text)]}
	return Articles


def Parents(Articles):
	"""Maps each issue slug to its publication slug: the publication whose issue list or CoverGrid names it, else the
	publication the issue's lead links to first."""
	Result = {}
	Publications = {s for s, a in Articles.items() if a["kind"] == "publication"}
	for Slug in Publications:
		Text = Articles[Slug]["text"]
		Named = set(re.findall(r"\]\(/([^)\s#?]+)\)", Text))
		for Block in re.findall(r"\{\{CoverGrid\s*\n(.*?)\}\}", Text, re.S):
			Named.update(Line.partition("|#|")[0].strip() for Line in Block.splitlines())
		for Issue in Named:
			if Issue in Articles and Articles[Issue]["kind"] == "issue":
				Result.setdefault(Issue, Slug)
	for Slug, Article in Articles.items():
		if Article["kind"] != "issue" or Slug in Result: continue
		Body = re.sub(r"^\{\{[^\n]*\}\}\s*$", "", Article["text"], flags=re.M)
		for Link in re.findall(r"\]\(/([^)\s#?]+)\)", Body):
			if Link in Publications:
				Result[Slug] = Link
				break
	return Result


def Manual():
	"""Topics chosen by reading each uncategorised publication's description (manual.json: slug -> [topic slugs])."""
	Path = os.path.join(Here, "manual.json")
	if not os.path.exists(Path): return {}
	with open(Path, encoding="utf-8") as File:
		Data = json.load(File)
	for Slug, List in Data.items():
		assert all(t in Topics for t in List), (Slug, List)
	return Data


def OwnTopics(Article, ManualTopics, Slug):
	"""Topics an article earns by itself: existing topic categories, mapped genres, groups, and manual choices."""
	Found = []
	for Cat in Article["cats"]:
		for Topic in ([Cat] if Cat in Topics else []) + Genres.get(Cat, []) + Groups.get(Cat, []):
			if Topic not in Found: Found.append(Topic)
	for Topic in ManualTopics.get(Slug, []):
		if Topic not in Found: Found.append(Topic)
	return Found


def TopicsFor(Articles):
	"""Returns slug -> ordered topics for every publication and issue; issues add their publication's topics."""
	ManualTopics = Manual()
	ParentOf = Parents(Articles)
	Own = {s: OwnTopics(a, ManualTopics, s) for s, a in Articles.items()}
	Result = {}
	for Slug, Article in Articles.items():
		Topics_ = list(Own[Slug])
		if Article["kind"] == "issue" and Slug in ParentOf:
			for Topic in Own[ParentOf[Slug]]:
				if Topic not in Topics_: Topics_.append(Topic)
		Result[Slug] = Topics_
	return Result, ParentOf
