# HTML prettifier verification

The web middleware uses AngleSharp 1.7.2 struct tokens for balanced UTF-8 Razor pages. It writes to a private UTF-8 buffer and only publishes it when the document succeeds. Tokenizer errors, unsupported contexts, incomplete documents and other encodings use the DOM formatter on the original input. Datastar fragments still bypass both. Both formatters share whitespace and removable-element sets. Neither is a sanitizer.

## Reproduce

Run from the repository root.

```powershell
dotnet test WikiWikiWorld.slnx -c Release
dotnet run -c Release --project benchmarks/HtmlPrettify -- benchmarks/HtmlPrettify/fixtures
```

The console project references the app. It exits with a failure code for a byte mismatch. Check UsedTokens as well as Exact. An input that uses fallback measures both the abandoned tokenizer attempt and DOM formatting. The xUnit tests enforce expected path selection.

For real pages pass a directory of unformatted UTF-8 HTML files in place of the fixtures. Use an isolated Development copy with a disposable database snapshot and loopback-only listeners. Omit the HtmlPrettifyMiddleware registration in that copy to capture decompressed Razor output. Use English Magazedia /, /time, /vanity-fair-november-1989, /gq-style-usa-summer-2017, /vogue and /playboy, Japanese /gq-usa and English /playboy/edit signed in with the development account described in PROJECT.md. Discard captures after testing because they include form tokens and editor content.

## December 12, 2026

Windows 11, .NET 11.0.0 Release, server GC. The isolated development site included the home page count changes from 962e2ea. Each process warmed up each page with 15 DOM and 30 candidate calls, then alternated batch order. Results report median milliseconds and allocated bytes per operation over nine batches of 10 DOM and 30 candidate calls. Stopwatch and GC.GetTotalAllocatedBytes are process measurements subject to background activity. No new packages were installed.

Both methods start with identical decoded markup and finish with UTF-8 bytes. The baseline uses the middleware's DOM serializer followed by UTF-8 encoding. All eight pages used the tokenizer and matched byte for byte. Summing the per-page medians for one of each page gave 69.40 vs 17.69 ms and 69.17 vs 19.05 ms. Allocations fell from about 23.1 MB to 5.9 MB. See [first run](run1.txt) and [second run](run2.txt).

### Full HTTP responses

An isolated loopback-only build selected the DOM or integrated path per request. No benchmark controls are present in the web app. The client reused an HTTPS connection, alternated order, warmed up five pairs and measured 30 pairs per page. Times include reading the whole response, with gzip for anonymous requests. The signed-in editor used the site's usual uncompressed path. Local medians exclude browser rendering and do not predict production latency.

| Page | DOM ms | Integrated ms | Reduction |
|---|---:|---:|---:|
| Home | 11.30 | 4.75 | 58.0% |
| Vanity Fair | 9.39 | 7.70 | 18.0% |
| Playboy | 38.78 | 23.38 | 39.7% |
| GQ Style | 17.12 | 12.61 | 26.3% |
| Vogue | 19.37 | 12.45 | 35.7% |
| Time | 7.80 | 6.74 | 13.7% |
| Japanese GQ | 5.38 | 4.16 | 22.6% |
| Playboy editor | 33.87 | 32.01 | 5.5% |

### Compatibility

The development sweep included 3,183 current English article slugs and 18 additional requests, including some repeated articles. One redirect was excluded. Of 3,200 HTML responses, 3,196 matched the reference on the direct path. Four used the DOM path on mismatched emphasis end tags. The comparison used the same raw HTML for both serializers, including the updated pullquote renderer and the repaired separator before data-icon-sprite. Separate signed-in, Arabic, Japanese and pseudolocalized checks also matched. Chromium verified that the Playboy citation list expanded, all 280 citations were present, and heading and citation backlink targets resolved.

The Release solution passed all 575 .NET tests. All nine benchmark fixtures matched, including four intentional fallbacks. The separate JavaScript harness passed 13 of 31 on both the unchanged checkout and the working copy. All 31 passed in a disposable copy with missing DOM mocks supplied for location, dataset, querySelectorAll, getElementById and window event registration. No JavaScript harness changes were included.
