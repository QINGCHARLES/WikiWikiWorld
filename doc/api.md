# WikiWikiWorld API Documentation

This document outlines the available REST API endpoints for the WikiWikiWorld application. 
Unless otherwise specified, APIs that require authentication must include a valid JWT token in the `Authorization` header.

```http
Authorization: Bearer <your_jwt_token>
```

### Multi-Site Targeting & `scripts/wiki_api.py`

Because a single WikiWikiWorld deployment serves multiple sites and language editions, every API endpoint resolves its `SiteId` and `Culture` from the request's `Host` header (for example `en.magazedia.com`, `en.cinepedia.wiki`, `en.magazedia.com.localhost:7126`, or `en.cinepedia.wiki.localhost:7126`).

When using `scripts/wiki_api.py`, pass `--host <hostname>` (or set the `WIKI_API_HOST` environment variable) to target a specific site or culture:

```bash
# Default targets Magazedia (en.magazedia.com in prod, en.magazedia.com.localhost in dev)
python scripts/wiki_api.py request dev GET api/article/wired

# Target Cinepedia in dev or prod
python scripts/wiki_api.py request dev --host en.cinepedia.wiki.localhost GET api/article/the-matrix
python scripts/wiki_api.py request prod --host en.cinepedia.wiki GET api/article/the-matrix
```

Before sending an article create or update, `wiki_api.py` refuses a title or text holding UTF-8 that was decoded in a Windows code page (`“` written as `ΓÇ£` or `â€œ`, `é` as `├⌐` or `Ã©`). This usually means `pdftotext` or another tool's console output was captured in PowerShell. Write such output to a file as UTF-8 and read that file instead.

---

## Authentication API

Base Path: `/api/auth`

### Issue Token
- **Endpoint**: `POST /api/auth/token`
- **Description**: Issues a JWT token in exchange for valid login credentials.
- **Request Body** (JSON):
  ```json
  {
      "Username": "your_username",
      "Password": "your_password"
  }
  ```
- **Responses**:
  - `200 OK`: Returns the JWT token string.
    ```json
    {
        "Token": "eyJhbGciOiJIUzI..."
    }
    ```
  - `400 Bad Request`: Validation failure (e.g., missing fields).
  - `401 Unauthorized`: Invalid credentials.

---

## Article API

Base Path: `/api/article`

### Get Article Revision
- **Endpoint**: `GET /api/article/{UrlSlug}`
- **Description**: Retrieves a specific or current article revision.
- **Query Parameters**:
  - `Revision` (optional string): a UTC timestamp naming an earlier revision, `yyyyMMddHHmmss` followed by up to seven fractional-second digits (the history page's revision links use all 21). It returns the earliest revision created within the span those digits name, so `20261126065328` finds a revision saved at 06:53:28.72194. If omitted, the latest current revision is returned. A requested revision is never replaced by the current one: an unreadable timestamp is a `400` and a missing revision a `404`.
- **Responses**:
  - `200 OK`: Returns the corresponding article revision object.
    ```json
    {
        "Id": 123,
        "CanonicalArticleId": "e12a4b3d-...",
        "SiteId": 1,
        "Culture": "en-US",
        "Title": "Article Title",
        "DisplayTitle": "Display Title",
        "UrlSlug": "article-title",
        "IsCurrent": true,
        "Type": "Article",
        "CanonicalFileId": null,
        "Text": "Markdown content here...",
        "RevisionReason": "Initial version",
        "CreatedByUserId": "f23b5c4e-...",
        "DateCreated": "2023-10-25T14:32:00+00:00",
        "DateDeleted": null
    }
    ```
  - `400 Bad Request`: Missing or invalid `UrlSlug`, or a `Revision` that is not a 14-to-21-digit timestamp.
  - `404 Not Found`: The article does not exist, or no revision was created within the requested `Revision` span.

### Create Article Revision
- **Endpoint**: `POST /api/article/{UrlSlug}`
- **Description**: Creates a new article from scratch. If the article type is `File`, it can optionally accept a file upload in the same request.
- **Authorization**: Requires Bearer Token.
- **Request Format**: `multipart/form-data`
  - `Title` (required string)
  - `DisplayTitle` (optional string): the page heading. Plain text, not Markdown; see [Display titles](#display-titles).
  - `Type` (required string): `"Article"`, `"Category"`, `"File"`, `"User"`, `"Info"`
  - `Text` (required string): stored with LF line endings; CRLF and lone CR are converted on every create and update.
  - `RevisionReason` (required string)
  - `Source` (optional string): Used only if `Type` is `"File"`.
  - `File` (required file): The image file (required if `Type` is `"File"`, ignored otherwise).
- **Responses**:
  - `200 OK`: `{"Message": "Article created successfully.", "Warnings": []}`. `Warnings` lists problems to fix: an issue article's `Title` that breaks the issue-title convention (`Publication - № N - Vol. X Issue Y - Date`; build one with `scripts/issue_titles.py`), Markdown emphasis in `DisplayTitle` (such as `*Milk*`, which shows the asterisks), an issue article's infobox `Issue` that differs from the title's designation, then, with line numbers, infobox problems (such as a key the site's infobox schema does not define), MediaWiki markup that shows as text (`[[Title|slug]]` links, `== Heading ==` headings, `''italic''`), `{{CoverCarousel}}` properties the carousel does not read (such as `Cover=` for `CoverImage=file:`) and covers with no `AltText`, covers or `{{Timeline}}` events with no `|~|` between them and invented separators such as `|@|`, invalid `{{Image}}` options or multi-image row issues (`Layout=aside`/`start` in a row, more than 3 images, empty items, stray separators, or row-only options on later items), an `{{IssueContents}}` or `{{IssueCredits}}` box that cannot be read and shows its raw source, an `{{Eyebrow}}` value that shows no label or is not in its canonical form (`MAGAZINE ISSUE` for `MAGAZINEISSUE`), an `{{Infobox PublicationIssue}}` with no issue Eyebrow, `{{CategoryMembers}}` markers that show as text (the old `{{CategoryArticles}}` name, an option other than `SkipLinked`, a marker inside a sentence) or repeat, the marker on a page that is not a category page, and a category page whose category has members but which does not list them ([category pages](category-members.md)), side boxes above an issue article's first paragraph, an issue article with no citations, email addresses, YouTube addresses or raw channel IDs in the text (use `{{YouTubeLink}}`), and `{{YouTubeLink}}` directives that do not validate. They never stop the save. Read them after every save and fix the article. See [Save warnings](../MARKDIG_EXTENSIONS.md#save-warnings).
  - `400 Bad Request`: Missing slug, invalid parameters, missing file for File type, or a slug containing `?`, `#` or `%` (they break the article's web address, so send them percent-encoded only to reach an existing article). Also refused, with the lines named: text that would show readers raw code (an `{{IssueContents}}` or `{{IssueCredits}}` box that cannot be read, or any `{{Name …}}` left as text) or hide part of the page (a box that never closes). Put a directive in backticks to show it on purpose.
  - `401 Unauthorized`: Missing or invalid token.
  - `409 Conflict`: An article with the slug already exists.

After creating a Magazedia issue article, edit the publication's [CoverGrid](../MARKDIG_EXTENSIONS.md#covergrid) using the update operation below. See the [issue publishing workflow](../prompts/magazedia-issue.md#update-the-publications-covergrid) for starting a grid, reusing an existing tile and checking the rendered link.

If a `CoverCarousel` reference has no current image, `Warnings` names the File slug and the carousel's line. Check the exact slug with `GET /api/file/{UrlSlug}` in the same site and language. The same check runs after an update.

For an issue with a confirmed neighbor, put one [IssueNavigation](../MARKDIG_EXTENSIONS.md#issuenavigation) line immediately before `{{Citations}}`. Send the bare current issue slug in `Previous=`, `Next=`, or both. The same warnings apply on create and update, for example `Line 16: {{IssueNavigation}} Next=missing-issue does not resolve to an active article in this site and language.` A missing cover alone allows a title-only link.

### Update Article Revision
- **Endpoint**: `PUT /api/article/{UrlSlug}`
- **Description**: Updates an existing article by creating a new revision and setting it as the current one.
- **Authorization**: Requires Bearer Token.
- **Request Body** (JSON):
  ```json
  {
      "CanonicalArticleId": "e12a4b3d-...", // optional Guid
      "Title": "Updated Title",
      "DisplayTitle": "Updated Display Title", // optional
      "Type": "Article", // one of "Article", "Category", "File", "User", "Info"
      "CanonicalFileId": null, // optional Guid
      "Text": "Updated markdown content...",
      "RevisionReason": "Fixed typos",
      "NewUrlSlug": "new-slug" // optional: renames the article
  }
  ```
- **Display title**: `DisplayTitle` follows the same rules as on create; see [Display titles](#display-titles).
- **Renaming**: Set `NewUrlSlug` to move the article to a new address. The new revision keeps the same `CanonicalArticleId`, so history, discussions and bookmarks follow it; earlier revisions keep the old slug. Omit it or leave it empty to keep the current slug. A `file:` prefix is ignored, as for lookups. The old address answers with a temporary `302` redirect to the new one until another current article takes the old slug. The authored text is preserved. `CoverGrid` and `IssueNavigation` resolve unclaimed former article slugs to the current revision. File references require the current file article slug.
- **Responses**:
  - `200 OK`: `{"Message": "Article revision updated successfully.", "Warnings": []}`, with `Warnings` as for create.
  - `400 Bad Request`: Missing slug or invalid parameters, `Title`, `Text` or `RevisionReason` empty or only whitespace, or `NewUrlSlug` is a reserved system path or contains `?`, `#` or `%`. Also refused, with the lines named: text that would show readers raw code (an `{{IssueContents}}` or `{{IssueCredits}}` box that cannot be read, or any `{{Name …}}` left as text) or hide part of the page (a box that never closes). Put a directive in backticks to show it on purpose.
  - `401 Unauthorized`: Missing or invalid token.
  - `404 Not Found`: Article does not exist.
  - `409 Conflict`: `NewUrlSlug` is occupied or the optional integer `ExpectedRevisionId` differs from the current revision's `Id`. Read and merge before resubmitting. Omitting it preserves unconditional updates.

### Display titles
`DisplayTitle` exists for the article's header, where a title can spread over several lines or show a logo. Write it for that place only. Everywhere else, including the browser tab, search results, the HTML sitemap and the upload page, the article is named by `Title`. The only other page that shows it is the article's Links page, which reuses the header.

**It is plain text, not Markdown.** Nothing formats it, so `*`, `_`, quote marks and HTML tags (including `<br>`) appear literally in the heading. Do not italicise it, even for a publication name. Publication names are italic in the article body, and Wikipedia italicises them in page titles, but neither convention applies to this field. Example: the lead sentence can say `***Stash*** is…`, but the display title is `Stash`, never `*Stash*`.

Leave it empty, or the same as `Title`, unless you need one of the two things it supports:

- **Line breaks**, written as a real newline (`\n` in JSON). Use one in place of the ` - ` separators in a title, so the heading breaks cleanly instead of wrapping at a stray hyphen. For example, the title `Outlander - Issue 01` gets the display title `"Outlander\nIssue 01"`.
- **Logo tokens**: `[[Fallback Text|#|file-slug]]` shows the current image from the `File` article `file-slug` in place of the text, and falls back to `Fallback Text` if the file is missing. A token alone on its line is shown as a block logo. Example: `"[[Outlander|#|outlander-logo]]\nIssue 01"`.
  - **Monochrome mask (default)**: `[[Outlander|#|outlander-logo]]` paints the file's alpha silhouette in `currentColor`.
  - **Publisher colors / unmasked** renders an unmasked `<img>` with `|#|color` so a mark can retain its fills. Use this for the exceptions documented in the [magazine logo workflow](magazine-logo-workflow.md). Do not theme the SVG internally with `@media (prefers-color-scheme: dark)`, `light-dark()` or `color-scheme`: Safari and iPhone browsers resolve them from the device's dark mode setting rather than the page's, so dark-mode colors appear on the light page. Use a light/dark pair instead.
  - **Light and dark logo pair**: `[[Mojo|#|mojo-logo-light|~|mojo-logo-dark]]` (or `[[Mojo|#|mojo-logo-light, mojo-logo-dark]]`) specifies separate light-mode and dark-mode `File` slugs within the file slot. Pairs render unmasked by default and switch with the active `color-scheme` (append `|#|mask` if both files are monochrome masks); both files must exist or the token falls back to `Fallback Text`.

Issue saves check that the heading begins with the publication's displayed name and any edition lines. The comparison uses the readable text of logo tokens and collapses whitespace, so a period logo, a different render mode, and a text heading can all use the same name and edition.

Slashes get optional break points automatically. After saving, `GET` the article and check that `DisplayTitle` contains no `*`, `_` or `<`.

### Get Article History
- **Endpoint**: `GET /api/article/{UrlSlug}/history`
- **Description**: Retrieves a timeline of revisions for a given article, sorted by newest first.
- **Responses**:
  - `200 OK`: A JSON array of revision history entries.
    ```json
    [
        {
            "Id": 124,
            "Title": "Updated Title",
            "UrlSlug": "article-title",
            "IsCurrent": true,
            "RevisionReason": "Fixed typos",
            "CreatedByUserId": "f23b5c4e-...",
            "DateCreated": "2023-10-26T10:00:00+00:00"
        },
        {
            "Id": 123,
            "Title": "Article Title",
            "UrlSlug": "article-title",
            "IsCurrent": false,
            "RevisionReason": "Initial version",
            "CreatedByUserId": "f23b5c4e-...",
            "DateCreated": "2023-10-25T14:32:00+00:00"
        }
    ]
    ```
  - `404 Not Found`: Article not found.

### Delete Article
- **Endpoint**: `DELETE /api/article/{UrlSlug}`
- **Description**: Soft-deletes the current revision of an article.
- **Authorization**: Requires Bearer Token, and the `DeleteArticles` permission (Senior Editor or Administrator) for anything other than the caller's own `@user` page. See [roles](roles-and-trusted-domains.md).
- **Responses**:
  - `200 OK`: Article deleted successfully.
  - `401 Unauthorized`: Missing or invalid token.
  - `403 Forbidden`: Another account's user page, the caller lacks the `DeleteArticles` permission, or the article is [locked](roles-and-trusted-domains.md#locking-an-article) (which also refuses updates and file uploads).
  - `404 Not Found`: Article not found.

### Article Locks
- **Endpoints**: `GET`, `PUT` and `DELETE /api/article/{UrlSlug}/lock` read, set and remove an article's [lock](roles-and-trusted-domains.md#locking-an-article).
- **Authorization**: Requires Bearer Token and the `LockArticles` permission (Administrator or Bot).
- **Body** for `PUT` (`application/json`): `{ "AllowedRoles": ["VIP", "Bot"], "Reason": "Repeated conflicted edits" }`. It replaces any current lock. `AllowedRoles` is required and takes `Senior Editor`, `Moderator`, `VIP` and `Bot`; `[]` means Administrators only. Include one of your own roles to keep editing. `Reason` is optional, at most 300 characters, and shown to signed-in people who cannot edit.
- **Response** `200 OK`, for all three. `EditorRoles` is empty when the article is unlocked:
  ```json
  { "IsLocked": true, "EditorRoles": ["Administrator", "VIP", "Bot"], "Reason": "Repeated conflicted edits", "LockedBy": "MaggieTheBot", "DateLocked": "2026-12-29T22:30:00+00:00" }
  ```
- **Errors**: `400 Bad Request` for an unknown role, missing `AllowedRoles` or a long reason; `401 Unauthorized`; `403 Forbidden` without the permission; `404 Not Found` for a missing article or a user page.
- Unlocking an article that is not locked succeeds. With `scripts/wiki_api.py` these calls need no `--prompts`.

---

## Trusted Domains API

Base Path: `/api/trusted-domains`. Requires a Bearer token. Trust is global across sites. Links to a trusted domain, or to any of its subdomains, render without `nofollow`. A proposal waits until an administrator confirms or denies it at `/wiki:admin/trusted-domains`. Members can also propose at `/wiki:trusted-domains`. See [roles and trusted link domains](roles-and-trusted-domains.md).

### List Trusted Domains and Your Proposals
- **Endpoint**: `GET /api/trusted-domains`
- **Response** `200 OK`:
  ```json
  {
    "Trusted": ["gq.com", "vogue.com"],
    "MyProposals": [
      { "Domain": "si.edu", "Status": "Pending", "DateProposed": "2026-11-24T06:07:05.55+00:00", "AdministratorNote": null }
    ]
  }
  ```
  `Status` is `Pending`, `Trusted`, `Denied` or `Revoked`. `AdministratorNote` is the reviewer's note, or the reason trust was withdrawn. `MyProposals` lists the caller's latest 50 proposals.

### Propose a Domain
- **Endpoint**: `POST /api/trusted-domains`
- **Body** (`application/json`): `{ "Domain": "https://www.vogue.com/about", "Reason": "Official site of Vogue magazine" }`. `Domain` may be a bare domain or any address on the site; it is reduced to the lowercase host. A leading `www.` is removed except for the GOV.UK portal, which keeps `www.gov.uk`. `Reason` is required and at most 1,000 characters.
- **Responses**:
  - `200 OK`: `{ "Domain": "vogue.com", "Status": "Pending" }`.
  - `400 Bad Request`: the domain is invalid or too broad (for example, an IP address, a bare top-level domain, or `gov.uk`), or the reason is missing or too long. Use `www.gov.uk` for the GOV.UK portal.
  - `409 Conflict`: the domain is already trusted, directly or through a parent domain, or is already waiting for review. There is nothing to do.
- Messages are in English on every culture.

---

## File API

Base Path: `/api/file`

### Upload File Revision
- **Endpoint**: `POST /api/file/{UrlSlug}`
- **Description**: Uploads an image file to the server and creates a new file revision for an existing File-type article. Validates that the uploaded file is a valid image format.
- **Authorization**: Requires Bearer Token.
- **Request Format**: `multipart/form-data`
  - `File`: The image file to be uploaded.
  - `Source` (optional string): The original source URL or attribution of the file.
  - `RevisionReason` (optional string): The reason for updating the file.
  - `Culture` (optional string): The culture of the source/reason text. Required if either `Source` or `RevisionReason` are provided.
- **Responses**:
  - `200 OK`: Returns metadata regarding the uploaded file.
    ```json
    {
        "CanonicalFileId": "e12a4b3d-...",
        "Filename": "image.jpg",
        "MimeType": "image/jpeg",
        "FileSizeBytes": 12345,
        "ImageWidthPixels": 1920,
        "ImageHeightPixels": 1080
    }
    ```
  - `400 Bad Request`: No file uploaded, invalid image format, or missing Culture when Source/RevisionReason provided.
  - `401 Unauthorized`: Missing or invalid token.
  - `404 Not Found`: Article not found or article is not of type File.

### Get File Metadata
- **Endpoint**: `GET /api/file/{UrlSlug}`
- **Description**: Retrieves metadata for the file article identified by the given slug.
- **Responses**:
  - `200 OK`: Returns the file's metadata object.
    ```json
    {
        "Filename": "image.jpg",
        "MimeType": "image/jpeg",
        "FileSizeBytes": 102400,
        "Type": "Image2D",
        "Source": "https://example.com/source-image",
        "ImageWidthPixels": 1920,
        "ImageHeightPixels": 1080,
        "DateCreated": "2023-10-25T14:32:00+00:00",
        "Url": "/sitefiles/1/123/image.jpg"
    }
    ```
  - `404 Not Found`: File not found.

---

## Search API

Base Path: `/api/search`

### Search Articles
- **Endpoint**: `GET /api/search`
- **Description**: Performs a site-wide search across both titles (prioritized) and content. Returns snippets of contextual text around the matched term.
- **Query Parameters**:
  - `Q` (required string): The search query.
- **Responses**:
  - `200 OK`: A list of search results.
    ```json
    [
        {
            "Title": "...",
            "UrlSlug": "...",
            "IsTitleMatch": true,
            "Snippet": null
        },
        {
            ...
        }
    ]
    ```
  - `400 Bad Request`: Missing query parameter.

---

## Common Workflows

### Creating a File Article with an Image

To create a new article that displays a file (e.g., an image upload), you can perform a single `POST` API call using `multipart/form-data`:

- **Endpoint**: `POST /api/article/{UrlSlug}`
- **Description**: Provide the standard article fields along with the `File` blob.
- **Form Fields**:
  - `Title`: "My New Image"
  - `Type`: "File"
  - `Text`: "This is a description of my image."
  - `RevisionReason`: "Initial upload"
  - `File`: *binary image data*

The system will automatically generate a `CanonicalFileId`, store the image, create the `FileRevision`, and bind it to the newly created `ArticleRevision`. To upload a replacement image later, use `POST /api/file/{UrlSlug}`.
