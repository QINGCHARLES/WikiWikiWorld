#nullable enable

using System.Text;
using System.Text.RegularExpressions;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html;
using AngleSharp.Html.Parser;

namespace WikiWikiWorld.Web;

/// <summary>
/// Formats full HTML responses, using DOM cleanup for documents outside the direct serializer’s supported subset.
/// </summary>
public sealed class HtmlPrettifyMiddleware(RequestDelegate Next)
{
    /// <summary>
    /// Formats complete UTF-8 pages directly when supported. Other HTML uses DOM serialization and Datastar fragments pass through verbatim.
    /// </summary>
    /// <param name="Context">The HTTP context.</param>
    /// <returns>A task that represents the completion of request processing.</returns>
    public async Task Invoke(HttpContext Context)
    {
        if (Context.Request.Headers["Datastar-Request"] == "true")
        {
            await Next(Context);
            return;
        }

        Stream OriginalBodyStream = Context.Response.Body;
        using MemoryStream CaptureStream = new();
        Context.Response.Body = CaptureStream;

        try
        {
            await Next(Context);

            if (!IsHtmlResponse(Context.Response))
            {
                CaptureStream.Seek(0, SeekOrigin.Begin);
                await CaptureStream.CopyToAsync(OriginalBodyStream, Context.RequestAborted);
                return;
            }

            CaptureStream.Seek(0, SeekOrigin.Begin);

            Encoding SelectedEncoding = GetEncoding(Context.Response.ContentType) ?? Encoding.UTF8;
            using StreamReader Reader = new(CaptureStream, SelectedEncoding, true, 1024, leaveOpen: true);
            string RawHtml = await Reader.ReadToEndAsync(Context.RequestAborted);

            ReadOnlyMemory<byte> ResponseBytes;
            if (SelectedEncoding.CodePage != Encoding.UTF8.CodePage ||
                !TokenFormatter.TryFormat(RawHtml, Context.RequestAborted, out ResponseBytes))
            {
                string FormattedHtml = await PrettifyHtmlAsync(RawHtml, Context.RequestAborted);
                ResponseBytes = SelectedEncoding.GetBytes(FormattedHtml);
            }

            Context.Response.Headers.ContentLength = null;
            Context.Response.Body = OriginalBodyStream;

            await Context.Response.Body.WriteAsync(ResponseBytes, Context.RequestAborted);
        }
        finally
        {
            Context.Response.Body = OriginalBodyStream;
        }
    }

    /// <summary>
    /// Determines whether the HTTP response contains HTML content.
    /// </summary>
    /// <param name="Response">The HTTP response to check.</param>
    /// <returns>True if the content type indicates HTML; otherwise, false.</returns>
    private static bool IsHtmlResponse(HttpResponse Response)
    {
        string? ContentType = Response.ContentType;
        return !string.IsNullOrWhiteSpace(ContentType)
            && ContentType.Contains("text/html", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Extracts the character encoding from the content type header.
    /// </summary>
    /// <param name="ContentType">The content type header value.</param>
    /// <returns>The encoding if found; otherwise, null.</returns>
    private static Encoding? GetEncoding(string? ContentType)
    {
        if (string.IsNullOrWhiteSpace(ContentType)) return null;
        int Index = ContentType.IndexOf("charset=", StringComparison.OrdinalIgnoreCase);
        if (Index < 0) return null;
        string Charset = ContentType[(Index + "charset=".Length)..].Trim().Trim(';').Trim();
        try { return Encoding.GetEncoding(Charset); } catch { return null; }
    }

    /// <summary>
    /// Parses and prettifies the HTML content using AngleSharp.
    /// </summary>
    /// <param name="Html">The raw HTML string to prettify.</param>
    /// <param name="CancellationToken">Stops parsing when the request is aborted.</param>
    /// <returns>The formatted HTML string.</returns>
    internal static async Task<string> PrettifyHtmlAsync(string Html, CancellationToken CancellationToken)
    {
        var Parser = new HtmlParser();
        using var Document = await Parser.ParseDocumentAsync(Html, CancellationToken);

        // STEP 1: Deep Clean (Normalize Whitespace & Remove Junk)
        Compact(Document);

        // STEP 2: Format (Indent Tags)
        var Formatter = new InlineAwarePrettyFormatter
        {
            Indentation = "\t",
            NewLine = "\n"
        };

        return Document.ToHtml(Formatter);
    }

    /// <summary>
    /// Normalizes whitespace and removes empty text nodes from the document.
    /// </summary>
    /// <param name="Document">The HTML document to compact.</param>
    private static void Compact(IDocument Document)
    {
        // Regex to collapse multiple whitespace (staircasing) into single space
        Regex NormalizeRegex = new(@"\s+");

        // Pre-process: Clean Script and Style tags explicitly
        // FIX: Using .ToList() to avoid ArgumentOutOfRangeException
        var scriptsAndStyles = Document.Descendants<IElement>()
            .Where(e => e.LocalName == "script" || e.LocalName == "style")
            .ToList();

        foreach (var element in scriptsAndStyles)
        {
            if (!string.IsNullOrEmpty(element.TextContent))
            {
                element.TextContent = element.TextContent.Trim();
            }
        }

        // Get all text nodes (Materialized with ToList to avoid concurrent modification)
        var textNodes = Document.Descendants<IText>().ToList();
        
        foreach (var node in textNodes)
        {
            var parent = node.ParentElement;
            if (parent == null) continue;

            // FIX: Robust check for Preserved Scopes (Textarea, Pre, ContentEditable)
            if (IsPreservedScope(parent)) continue;

            string parentTag = parent.LocalName;

            // NORMALIZE: Replace "Text   \n   Text" with "Text Text".
            if (!string.IsNullOrEmpty(node.Data))
            {
                node.Data = NormalizeRegex.Replace(node.Data, " ");
            }

            // CLEANUP: Handle purely whitespace nodes
            if (string.IsNullOrWhiteSpace(node.Data))
            {
                // If it's just empty space inside a Layout tag, delete it.
                // Keeps the DOM tree clean for the formatter.
                if (HtmlFormattingRules.Layout.Contains(parentTag) || node.Parent == Document)
                {
                    node.Remove();
                    continue;
                }
            }

            // TRIM EDGES: Fixes the "newline after <li>" and "pushed left text in <p>"
            if (HtmlFormattingRules.Content.Contains(parentTag))
            {
                if (node == parent.FirstChild)
                {
                    node.Data = node.Data.TrimStart();
                }
                if (node == parent.LastChild)
                {
                    node.Data = node.Data.TrimEnd();
                }

                if (string.IsNullOrEmpty(node.Data))
                {
                    node.Remove();
                }
            }
        }

        // FINAL PASS: Remove empty content elements (e.g. <p></p>) that contribute
        // nothing to rendering. We deliberately exclude elements that may be empty
        // by design (void elements like <br>/<img>, form controls, layout containers,
        // and elements with semantic meaning even when empty like <td>).
        // Loop because removing an empty element may leave its parent empty.
        bool RemovedAny;
        do
        {
            RemovedAny = false;
            var EmptyElements = Document.Descendants<IElement>()
                .Where(El => HtmlFormattingRules.Removable.Contains(El.LocalName) && !El.HasChildNodes)
                .ToList();

            foreach (var El in EmptyElements)
            {
                El.Remove();
                RemovedAny = true;
            }
        } while (RemovedAny);

        // Strip empty data-* attributes. A `data-foo=""` carries no information
        // that `data-foo` selectors or `dataset` access can distinguish from
        // the attribute being absent, and Razor's null-attribute suppression
        // doesn't always fire as expected for switch-expression values.
        var ElementsWithAttrs = Document.Descendants<IElement>()
            .Where(El => El.Attributes.Length > 0)
            .ToList();

        foreach (var El in ElementsWithAttrs)
        {
            var EmptyDataAttrs = El.Attributes
                .Where(A => A.Name.StartsWith("data-", StringComparison.OrdinalIgnoreCase)
                            && string.IsNullOrEmpty(A.Value))
                .Select(A => A.Name)
                .ToList();

            foreach (var Name in EmptyDataAttrs)
            {
                El.RemoveAttribute(Name);
            }
        }
    }

    /// <summary>
    /// Checks if the element is within a context where whitespace must be preserved exactly.
    /// Includes &lt;textarea&gt;, &lt;pre&gt;, &lt;code&gt;, and any element with contenteditable="true".
    /// </summary>
    private static bool IsPreservedScope(IElement? element)
    {
        while (element != null)
        {
            var name = element.LocalName;
            
            // Tag-based preservation
            if (name.Equals("pre", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("textarea", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("script", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("style", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("code", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("template", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Attribute-based preservation (contenteditable)
            var contentEditable = element.GetAttribute("contenteditable");
            if (string.Equals(contentEditable, "true", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(contentEditable, "", StringComparison.OrdinalIgnoreCase)) // contenteditable="" means true
            {
                return true;
            }

            // CSS-based preservation (basic check)
            var style = element.GetAttribute("style");
            if (!string.IsNullOrEmpty(style) && 
               (style.Contains("white-space: pre", StringComparison.OrdinalIgnoreCase) || 
                style.Contains("white-space:pre", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            element = element.ParentElement;
        }
        return false;
    }
}

/// <summary>
/// Extension methods for adding the <see cref="HtmlPrettifyMiddleware"/>.
/// </summary>
public static class HtmlPrettifyMiddlewareExtensions
{
    /// <summary>
    /// Adds the <see cref="HtmlPrettifyMiddleware"/> to the application's request pipeline.
    /// </summary>
    /// <param name="ApplicationBuilder">The <see cref="IApplicationBuilder"/> instance.</param>
    /// <returns>The <see cref="IApplicationBuilder"/> instance.</returns>
    public static IApplicationBuilder UseHtmlPrettify(this IApplicationBuilder ApplicationBuilder) =>
        ApplicationBuilder.UseMiddleware<HtmlPrettifyMiddleware>();
}