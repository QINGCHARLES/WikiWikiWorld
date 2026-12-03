"""Dry-run statistics: topic coverage, issues without a parent, slug derivation check, and the list of publications
that still need topics chosen by hand (written to todo.tsv in the current directory).

Usage: python scripts/topic_migration/stats.py <app.db>
"""
import collections, os, sqlite3, sys
from articles import Load, TopicsFor

Db = sys.argv[1]
Articles = Load(Db)
TopicsOf, ParentOf = TopicsFor(Articles)

# Derived slugs must match the site's own membership index.
Connection = sqlite3.connect(f"file:{Db}?mode=ro", uri=True)
Indexed = collections.defaultdict(set)
for Slug, Cat in Connection.execute("""select r.UrlSlug, m.CategorySlug from ArticleCategoryMemberships m
	join ArticleRevisions r on r.Id = m.ArticleRevisionId
	where r.IsCurrent = 1 and r.DateDeleted is null and r.SiteId = 1 and r.Culture = 'en' and r.Type = 0"""):
	Indexed[Slug].add(Cat)
Mismatch = [(s, sorted(set(a["cats"]) ^ Indexed[s])) for s, a in Articles.items() if set(a["cats"]) != Indexed[s]]
print("slug derivation mismatches:", len(Mismatch), Mismatch[:10])

Kinds = collections.Counter(a["kind"] for a in Articles.values())
print("kinds:", dict(Kinds))
for Kind in ("publication", "issue", "other"):
	With = sum(1 for s, a in Articles.items() if a["kind"] == Kind and TopicsOf[s])
	print(f"{Kind}: {With} of {Kinds[Kind]} have topics")
print("issues without a parent publication:", sum(1 for s, a in Articles.items() if a["kind"] == "issue" and s not in ParentOf))
print("topic counts:", collections.Counter(t for v in TopicsOf.values() for t in v).most_common())

with open("todo.tsv", "w", encoding="utf-8") as File:
	for Slug, Article in sorted(Articles.items()):
		if Article["kind"] == "publication" and not TopicsOf[Slug]:
			File.write(f"{Slug}\t{Article['title']}\t{Article['short']}\n")
