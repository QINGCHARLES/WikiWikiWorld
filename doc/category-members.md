# Category pages and `{{CategoryMembers}}`

A category page is an ordinary article of **Type: Category** whose slug is `category:<category-slug>`, such as
`category:fashion-magazines`. Write anything on it — an introduction, headings, lists, notes, footnotes, citations —
and put `{{CategoryMembers}}` on a line of its own where the list of members belongs:

```markdown
Fashion magazines cover clothing, beauty and the people who make them.

{{CategoryMembers}}
```

The marker finds the members by the page's own slug: `category:fashion-magazines` lists every article containing
`{{Category Fashion magazines}}`, or any explicit reference to that identity such as
`{{Category Fashion periodicals|#|fashion-magazines}}` ([category slugs](category-slugs.md)). The page's title has no
effect on membership. Existing Category-type pages stored with a bare slug also work, but category links point to
`/category:<slug>`, so new pages use the prefixed slug.

The marker was called `{{CategoryArticles}}` until December 2026. The old name now shows as text, and saving a page
that uses it returns a warning naming the new one.

## Sections: `{{CategoryMembers SkipLinked}}`

To lay a category out in sections, list some members by hand with ordinary links, and finish with
`{{CategoryMembers SkipLinked}}`, which lists only the members the page does not already link:

```markdown
The magazines that defined London's 1990s club scene.

## The style press

- [i-D](/i-d), which started as a stapled fanzine in 1980
- [The Face](/the-face)

## Everything else

{{CategoryMembers SkipLinked}}
```

- **What counts as linked:** an ordinary Markdown link to the member anywhere on the page, above or below the marker,
  written root-relative (`/i-d`, `/file:cover-of-i-d-1`). The query string and `#fragment` are ignored. A plain
  mention of the name without a link does not count; nor do absolute addresses (`https://en.magazedia.com/i-d`), images,
  links that other directives generate, or a link to a redirect (it counts as the redirect, not its target).
- **Notes beside entries:** hand-list the members you have something to say about, with the note after the link, and
  let `SkipLinked` list the rest. There is no separate note syntax.
- **Headings:** the plain `{{CategoryMembers}}` prints its own "Articles in this category" heading. `SkipLinked` prints
  none, because it sits under a heading you write, such as "Everything else". When the page links every member, the
  `SkipLinked` list is simply absent.
- **Keep a list on every page:** a member the page neither links nor lists through a marker cannot be reached from it.
  A category page with members and no marker gets a save warning (below); a page that hand-lists only some members
  needs `SkipLinked` for the rest.

## Pages nobody has written

When `/category:<slug>` has no page but at least one article belongs to the category, the site shows an automatic page:

- its title is the label editors use for the category: the most common label among the `{{Category}}` references in its
  ten oldest members (the earliest wins a tie), or the slug made readable when none names it;
- its text is exactly `{{CategoryMembers}}`, rendered like a written page;
- it has no history, authors, discussion, bookmarks or Edit button; instead a note says nobody has written the page yet,
  with a **Write this page** link;
- it carries `noindex`, so search engines index a category once someone writes its page (many categories have a single
  member, and a bare generated list is thin content).

A category with no members and no page is a 404, as before, and so is any `?Revision=` request for an unwritten page.

**Write this page** opens the editor with the type set to Category, the slug fixed, the label as the title and
`{{CategoryMembers}}` as the text. The editor never offers a category page's slug for editing: it is the category's
identity, which `{{Category}}` references point at.

## Save warnings

Saving through the editor or the API returns these warnings; like all save warnings, they never stop the save:

| Problem | Warning |
| --- | --- |
| `{{CategoryArticles}}` | It was renamed `{{CategoryMembers}}`, so it shows as text. |
| An option other than `SkipLinked`, such as `{{CategoryMembers Foo}}` | It shows as text; the only option is `SkipLinked`. |
| The marker in a sentence instead of on its own line | It must be on a line of its own. |
| More than one list on a page | Members show more than once; use one. |
| The marker on a page that is not Type: Category | It lists members only on a category page; here it shows a note. |
| A category page with members but no marker | The category has N members, but the page does not list them. |

Markers in code (fenced, inline or indented) are examples and are not checked.

## Listing, order and paging

The list contains current, non-deleted members of the same site and language, including file and category articles
when they explicitly belong to the category. It uses plain-text article titles and the application's canonical article
links. Titles and URLs are escaped. Ordering is SQLite's default title ordering, then revision ID to resolve ties; it is
deterministic, not language-specific collation.

Results are paged at 100 links using `?CategoryPage=2` and ordinary Previous/Next links. `SkipLinked` leaves out the
linked members before counting and paging, so its pages stay full. Numeric values outside the available range are
clamped. An empty plain list shows a short empty-state message. Pagination needs no JavaScript and works with the
site's ordinary list/link styles. Membership is always current, even while reading an old revision of the category
page; pagination links open the current category page.

On other article types, the marker displays a placement message. Malformed markers, inline code, fenced code, and
indented code do not create lists. No membership query runs without the marker.

## Implementation

`MarkDigExtensions/CategoryMembers.cs`. Every member lookup — the list, its count, the automatic page, the label and
the save warning — composes on one parameterized query (`CategoryMembersExtension.QueryMembers`): an indexed
membership lookup joined to scoped current revisions. It does not load or scan member article bodies, except the
automatic page's label lookup, which parses at most ten. `SkipLinked` adds the linked slugs as one JSON parameter
(EF translates the `Contains` to `json_each`), so the SQL does not change with the number of links. Existing databases
need the membership schema, save-time indexing, and backfill; see [deployment procedure](category-membership-schema.md).

The query uses SQLite's `CROSS JOIN` to preserve membership-first lookup order. Query-plan inspection showed ordinary
LINQ joins starting from the site's article index instead. The SQL explicitly enforces site, culture, current, and
non-deleted scope; SQLite integration tests cover those conditions. Named parameters avoid a paging parameter
collision observed with EF-generated names.

The automatic page is built in `Pages/Article/View.cshtml.cs` (`BuildAutomaticCategoryPageAsync`) as an unsaved
revision (`CategoryMembersExtension.BuildAutomaticPage`); the editor prefill is in `Pages/Article/CreateEdit.cshtml.cs`.

Verification: `dotnet test tests/WikiWikiWorld.Web.Tests -c Release --filter FullyQualifiedName~CategoryMembersTests`.
