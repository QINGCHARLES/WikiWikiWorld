# Article editor redesign

Implemented locally on 14 December 2026 · [Create/Edit](../src/WikiWikiWorld.Web/Pages/Article/CreateEdit.cshtml) · [Editor styles](../src/WikiWikiWorld.Web/wwwroot/css/pages/article-editor.css)

An editor opening an issue to fix a paragraph should see the issue name and several lines of editable text immediately. Someone creating a page should see where to name it. Someone following **Upload New Version** should land on the current file and its replacement control.

## Design references and results

The home page gives the covers room and uses restrained pill controls. The Edge and Stern pages lead with the identity of the publication. W Logo pairs a generous preview with a compact charcoal File details panel. Discussion keeps the parent article in view while giving its own task a clear heading. The editor can borrow each of those decisions without repeating the reader's masthead.

The previous editor gave “Edit Article” the most prominence. Nested padding, repetitive hints and a three-row display title pushed the writing below almost the entire first screen. A large red panel for infrequent actions competed with the save controls.

Signed-in local Chrome measurements in CSS pixels, taken from the top of the document to the top of the Markdown field at initial load, without a fragment.

| Page | 1440 × 900 before → after | 390 × 844 before → after |
| --- | ---: | ---: |
| New article | 847 → 270 | 802 → 606 |
| Edge Issue No. 1 | 853 → 270 | 804 → 606 |
| W Logo file | 1,394 → 444 | 1,214 → 772 |

At 390 px the writing area grew from 301 to 353 px wide, with eight full lines visible on the Edge issue. The W Logo thumbnail now has a defined box with contained scaling. The old desktop editor rendered it at 2 × 2 px.

## Layout

1. **Identify the article.** Keep the common site header and wide content limit. Use a small pencil and “Edit article” or “Edit file” above a wrapping serif heading with the saved title. Keep raw logo tokens and line breaks in the display-title control. Use “New article” for creation and show any prefilled identity. Keep the heading stable while the contributor changes the title.
2. **Give the source the main column.** Remove the enclosing grey box. Use a resizable native textarea with a quiet paper tone, thin edge, readable monospace type, comfortable line spacing and a clear focus ring. Use the site's sans serif for controls. Put a native **Formatting help** disclosure beside the label with the video examples and header helper. Keep the required indication next to the label.
3. **Keep Article details open.** Borrow the charcoal panel and lime heading from File details. Make the heading static and show every applicable field immediately, including the optional **Display title** even when empty. Keep title, type and slug consistently labelled. Show slug constraints where they help. Explain line breaks and logo syntax, including that ordinary Markdown emphasis stays literal. Drop hints like “The main title of your article”.
4. **Make files recognizable.** Show the current image or video poster on a small mat with an explicit thumbnail box, contained scaling, filename, dimensions, format and correctly labelled size. Pair it with the existing dotted upload control, wrapping when needed. Distinguish the current revision from a selection waiting to upload. Keep format limits and the file-history note near the control. Allow a shorter description area for file pages.
5. **Finish with a single save row.** Pair the optional edit summary with a quiet Cancel and one lime pill for Save changes or Create article. Keep the history explanation and 500-character limit. Wrap below the summary when space runs out. Put permitted Revert and Delete actions inside **Manage article** below the form. Keep their consequence text, confirmation steps and separate submission paths. Use warning colours only inside the expanded section.

### Small screens and errors

Use available space to switch from a broad source column and roughly 18rem of details to a single column. On phones, place **Article details** above the source. Keep title and display title full width. Pair type and slug where they fit and stack them on narrower screens. Keep the pane open through rotation, validation and keyboard use, with or without JavaScript. Keep file replacement next to the current file where space permits. Avoid fixed bars over the keyboard.

Show a failed save near the top and reveal the affected control with its explanation. Keep entered values, creation versus edit mode and current file context. Do not hide a field with an error. Distinguish received-but-pending uploads from rejected saves. Preserve the existing post-save warnings on the article.

## Implementation order

1. Restructure the Razor form and move its inline styles to a page-only stylesheet loaded through `PageHead`. Scope selectors to the editor, especially the current unscoped `.button` and `.alert` rules. Use existing theme tokens, shared controls, the icon sprite and logical spacing. Keep the normal site shell, Carbon theme and other sites intact.
2. The editor stylesheet owns upload visibility through the selected File option. Keep [the existing uploader](../src/WikiWikiWorld.Web/Pages/Article/_DitherUpload.cshtml), its named controls and multipart form. Preserve `#file-upload-section` as the target of [Upload New Version](../src/WikiWikiWorld.Web/Pages/Article/View.cshtml). Check Cancel against the original article address, including the file namespace, even after an attempted rename.
3. Wire up error states, localize new labels in Japanese and Arabic and verify restricted variants. Retain `OriginalUrlSlug`, the category's fixed identity and user-page ownership and hidden fields. Preserve redirect rules, permissions, antiforgery and revision handling. Keep this pass focused on layout and interaction with the existing Markdown editor. No new rendering pipeline, autosave, dependencies or schema changes.

## Acceptance checks

- At 1440 × 900 and 390 × 844 with the full site header, show at least eight editable lines on the Edge issue before scrolling. Aim for at least 340 px of writing width at 390 px. On a new article, show the required identity fields and the start of the writing area. On W Logo, show a recognizable thumbnail, Replace file and the start of the description. Check narrow screens down to 320 px and long titles at increased zoom.
- Exercise keyboard navigation, focus, native validation, server errors, light, dark and system appearance, Arabic layout and Japanese labels. Check signed-out handling, ordinary contributors and administrators, with and without JavaScript.
- On disposable local content, verify creation, rename, duplicate slug, summary in history, Cancel, category, user page, redirect, and authorized and unauthorized management states. Check direct file replacement, switching type, image and video selection, removal, progress, network failure and retry. Confirm the header, account menu and confirmation dialog keep their shared styles.
- Run `dotnet build WikiWikiWorld.slnx -c Release`, `dotnet test WikiWikiWorld.slnx -c Release --no-build` and `python scripts/localization.py check`. Repeat the browser measurements on the implemented page.
- For local MP4 tests, put FFmpeg and ffprobe on the test process's PATH. Check that `ffmpeg -hide_banner -h filter=scale` lists `reset_sar`. The existing poster command failed with FFmpeg 7.0.2 and passed with 9.0.2.
