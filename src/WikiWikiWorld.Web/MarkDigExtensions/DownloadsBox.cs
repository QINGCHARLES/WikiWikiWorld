using Markdig;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using System.Globalization;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Extensions;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.MarkdigExtensions;

// Block-level element for the DownloadsBox
/// <summary>
/// Block-level element representing a download box for a specific file hash.
/// </summary>
/// <param name="Parser">The block parser used to create this block.</param>
public class DownloadsBoxBlock(BlockParser Parser) : ContainerBlock(Parser)
{
    /// <summary>
    /// Gets or initializes the SHA256 hash of the file to download.
    /// </summary>
    public required String Hash { get; init; }

    /// <summary>
    /// Gets or sets the cached download URL information.
    /// </summary>
    public DownloadUrl? CachedDownload { get; set; }

    /// <summary>
    /// Gets or sets the username of the user who uploaded this download.
    /// </summary>
    public String? UploadedByUserName { get; set; }
}

// Block parser for DownloadsBoxBlock
/// <summary>
/// Parser for the {{DownloadsBox ...}} block.
/// </summary>
public class DownloadsBoxBlockParser : BlockParser
{
    private const String MarkerStart = "{{DownloadsBox ";
    private const String MarkerEnd = "}}";

    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadsBoxBlockParser"/> class.
    /// </summary>
    public DownloadsBoxBlockParser()
    {
        // Trigger when a line starts with '{'
        OpeningCharacters = ['{'];
    }

    /// <inheritdoc/>
    public override BlockState TryOpen(BlockProcessor Processor)
    {
        Markdig.Helpers.StringSlice Slice = Processor.Line;
        Slice.TrimStart(); // Trim leading whitespace
        Int32 StartPosition = Slice.Start;

        if (!Slice.Match(MarkerStart))
        {
            return BlockState.None;
        }

        Slice.Start += MarkerStart.Length;
        Int32 EndPos = Slice.Text.IndexOf(MarkerEnd, Slice.Start, StringComparison.Ordinal);
        if (EndPos == -1)
        {
            Slice.Start = StartPosition;
            return BlockState.None;
        }

        String HashContent = Slice.Text.Substring(Slice.Start, EndPos - Slice.Start).Trim();
        if (String.IsNullOrWhiteSpace(HashContent))
        {
            Slice.Start = StartPosition;
            return BlockState.None;
        }

        DownloadsBoxBlock Block = new(this)
        {
            Hash = HashContent,
            Column = Processor.Column,
            Line = Processor.LineIndex,
            Span = new SourceSpan(Processor.Start, Processor.Line.End)
        };

        Processor.NewBlocks.Push(Block);
        Slice.Start = EndPos + MarkerEnd.Length;
        return BlockState.BreakDiscard;
    }
}

// Block renderer for DownloadsBoxBlock
/// <summary>
/// Renders the <see cref="DownloadsBoxBlock"/> as an HTML aside element.
/// </summary>
/// <param name="ApprovedDomains">The live trusted-domain list; a download hosted on one of these domains is followed, any other gets <c>nofollow</c>.</param>
public class DownloadsBoxBlockRenderer(IReadOnlyList<string> ApprovedDomains) : HtmlObjectRenderer<DownloadsBoxBlock>
{

    /// <inheritdoc/>
    protected override void Write(HtmlRenderer Renderer, DownloadsBoxBlock Block)
    {
        ArgumentNullException.ThrowIfNull(Renderer);
        ArgumentNullException.ThrowIfNull(Block);

        // Start the downloads box
        Renderer.Write("<aside class=\"downloads-box\">");

        if (Block.CachedDownload is not null)
        {
            RenderDownload(Renderer, Block.CachedDownload, Block.UploadedByUserName, ApprovedDomains);
        }
        else
        {
            Renderer.Write($"<p>{HtmlEscape(SharedResource.Text("Download file not available."))}</p>");
        }

        Renderer.Write("</aside>");
    }

    /// <summary>
    /// Renders a single download entry with file icon, filename, metadata, provider, and download button.
    /// </summary>
    /// <param name="Renderer">The HTML renderer.</param>
    /// <param name="Download">The download URL information.</param>
    /// <param name="UploadedByUserName">The username of the uploader, if available.</param>
    /// <param name="ApprovedDomains">Trusted domains whose download links are followed; every other host gets <c>nofollow</c>.</param>
    private static void RenderDownload(HtmlRenderer Renderer, DownloadUrl Download, String? UploadedByUserName, IReadOnlyList<string> ApprovedDomains)
    {
        String FileSizeText = FormatFileSize(Download.FileSizeBytes);
        String FileFormatText = DownloadsBoxExtension.FileFormat(Download);
        if (String.IsNullOrWhiteSpace(FileFormatText))
        {
            FileFormatText = "FILE";
        }

        // Render file info with the file type's icon to the left of the filename and metadata/provider below
        Renderer.Write("<div>");
        Renderer.Write($"<span><svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1.5\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"><path stroke=\"none\" d=\"M0 0h24v24H0z\" fill=\"none\"/>{FileIconPaths(FileFormatText)}</svg></span>");
        Renderer.Write("<div>");
        Renderer.Write($"<p class=\"filename\">{HtmlEscape(Download.Filename)}</p>");
        Renderer.Write($"<p class=\"filesize\">{HtmlEscape(FileFormatText)} &middot; {FileSizeText}</p>");
        if (!String.IsNullOrWhiteSpace(UploadedByUserName))
        {
            String EscapedUserName = HtmlEscape(UploadedByUserName);
            Renderer.Write($"<p class=\"provider\">{SharedResource.FormatHtml("Provided by {0}", $"<a href=\"/@{EscapedUserName}\">@{EscapedUserName}</a>")}</p>");
        }
        Renderer.Write("</div>");
        Renderer.Write("</div>");

        // Render download button
        // EnrichAsync only caches records whose address is an absolute http(s) URL; it is still encoded as an attribute value.
        // Addresses are user-submitted, so they follow the same trusted-domain nofollow rule as other outside links.
        String Address = Download.DownloadUrls ?? string.Empty;
        String RelValue = WikiWikiWorld.Web.Helpers.LinkDomainHelper.IsApprovedDomain(Address.Trim(), ApprovedDomains)
            ? "noopener noreferrer"
            : "nofollow noopener noreferrer";
        // The Umami tracker in _Layout records clicks on elements carrying data-umami-event, with each
        // data-umami-event-* attribute as a property. Only the file goes in them, never anything about the visitor.
        String EscapedHash = HtmlEscape(Download.HashSha256);
        Renderer.Write($"<a class=\"button\" data-hash=\"{EscapedHash}\" data-umami-event=\"Download\" data-umami-event-hash=\"{EscapedHash}\" data-umami-event-file=\"{HtmlEscape(Download.Filename)}\" href=\"{HtmlEscape(Address)}\" target=\"_blank\" rel=\"{RelValue}\">");
        Renderer.Write("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\">");
        Renderer.Write("<path stroke=\"none\" d=\"M0 0h24v24H0z\" fill=\"none\"/>");
        Renderer.Write("<path d=\"M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2 -2v-2\" />");
        Renderer.Write("<path d=\"M7 11l5 5l5 -5\" />");
        Renderer.Write("<path d=\"M12 4l0 12\" />");
        Renderer.Write($"</svg>{HtmlEscape(SharedResource.Text("Download"))}</a>");
    }

    /// <summary>
    /// Chooses the drawing for a download's file icon: a page lettered PDF or ZIP for those formats,
    /// and a blank page for every other, so the icon never claims a type the file is not.
    /// </summary>
    /// <param name="FileFormat">The filename's extension in upper case, without its dot.</param>
    /// <returns>SVG path elements for a 24 by 24 view box.</returns>
    private static String FileIconPaths(String FileFormat) => FileFormat switch
    {
        "PDF" => "<path d=\"M14 3v4a1 1 0 0 0 1 1h4\" /><path d=\"M5 12v-7a2 2 0 0 1 2 -2h7l5 5v4\" /><path d=\"M5 18h1.5a1.5 1.5 0 0 0 0 -3h-1.5v6\" /><path d=\"M17 18h2\" /><path d=\"M20 15h-3v6\" /><path d=\"M11 15v6h1a2 2 0 0 0 2 -2v-2a2 2 0 0 0 -2 -2h-1z\" />",
        "ZIP" => "<path d=\"M14 3v4a1 1 0 0 0 1 1h4\" /><path d=\"M5 12v-7a2 2 0 0 1 2 -2h7l5 5v4\" /><path d=\"M16 18h1.5a1.5 1.5 0 0 0 0 -3h-1.5v6\" /><path d=\"M12 15v6\" /><path d=\"M5 15h3l-3 6h3\" />",
        _ => "<path d=\"M14 3v4a1 1 0 0 0 1 1h4\" /><path d=\"M17 21h-10a2 2 0 0 1 -2 -2v-14a2 2 0 0 1 2 -2h7l5 5v11a2 2 0 0 1 -2 2z\" />"
    };

    /// <summary>
    /// Formats a file size in bytes to a human-readable string.
    /// </summary>
    /// <param name="Bytes">The file size in bytes.</param>
    /// <returns>A formatted string like "1.5 MB".</returns>
    private static String FormatFileSize(Int64 Bytes)
    {
        String[] Suffixes = { "B", "KB", "MB", "GB", "TB" };
        Int32 Order = 0;
        Double Size = Bytes;

        while (Size >= 1024 && Order < Suffixes.Length - 1)
        {
            Order++;
            Size /= 1024;
        }

        String FormattedSize = Size < 10
            ? Size.ToString("0.##", CultureInfo.InvariantCulture)
            : Size.ToString("0", CultureInfo.InvariantCulture);

        return $"{FormattedSize} {Suffixes[Order]}";
    }

    /// <summary>
    /// HTML-escapes a string for safe rendering.
    /// </summary>
    /// <param name="Text">The text to escape.</param>
    /// <returns>The HTML-escaped text.</returns>
    private static String HtmlEscape(String Text) => Text
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;")
        .Replace("'", "&#39;");
}

// Extension to register the DownloadsBox block parser and renderer
/// <summary>
/// Extension to register the DownloadsBox block parser and renderer.
/// </summary>
/// <param name="ApprovedDomains">The live trusted-domain list passed to the renderer to decide <c>nofollow</c> on the download button.</param>
public class DownloadsBoxExtension(IReadOnlyList<string> ApprovedDomains) : IMarkdownExtension
{
    /// <inheritdoc/>
    public void Setup(MarkdownPipelineBuilder Pipeline)
    {
        if (!Pipeline.BlockParsers.Contains<DownloadsBoxBlockParser>())
        {
            Pipeline.BlockParsers.Add(new DownloadsBoxBlockParser());
        }
    }

    /// <inheritdoc/>
    public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
    {
        if (Renderer is HtmlRenderer HtmlRenderer &&
            !HtmlRenderer.ObjectRenderers.Any(r => r is DownloadsBoxBlockRenderer))
        {
            HtmlRenderer.ObjectRenderers.Add(new DownloadsBoxBlockRenderer(ApprovedDomains));
        }
    }

    /// <summary>
    /// Names a download's format from its filename, as shown in the box and in the page title.
    /// </summary>
    /// <param name="Download">The download record.</param>
    /// <returns>The filename's extension in upper case without its dot, such as "PDF"; empty when it has none.</returns>
    public static string FileFormat(DownloadUrl Download) =>
        Path.GetExtension(Download.Filename).TrimStart('.').ToUpperInvariant();

    /// <summary>The <c>DownloadUrlStatus.Status</c> code of a record that must not be offered.</summary>
    public const string RejectedStatus = "REJECTED";

    /// <summary>
    /// Reports whether a stored download address is an absolute http or https URL, the only kind written into the box's link.
    /// </summary>
    /// <param name="Address">The stored <see cref="DownloadUrl.DownloadUrls"/> value.</param>
    /// <returns><see langword="true"/> for a usable web address.</returns>
    public static bool IsWebAddress(string? Address) =>
        Uri.TryCreate(Address?.Trim(), UriKind.Absolute, out Uri? Parsed)
        && (Parsed.Scheme == Uri.UriSchemeHttps || Parsed.Scheme == Uri.UriSchemeHttp);

    /// <summary>
    /// Asynchronously fetches download information for all download boxes in the document.
    /// </summary>
    /// <remarks>
    /// Hashes are matched in lowercase. Deleted records (by the query filter), records whose status is REJECTED, and records
    /// without an absolute http or https address are treated as unavailable. If a site still holds more than one active record
    /// for a hash, the newest is shown rather than failing the page.
    /// </remarks>
    /// <param name="Document">The markdown document to process.</param>
    /// <param name="Context">The database context.</param>
    /// <param name="SiteId">The current site ID.</param>
    /// <param name="CancellationToken">A cancellation token.</param>
    public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context, int SiteId, CancellationToken CancellationToken = default)
    {
        // 1. Find the blocks specifically for this extension
        List<DownloadsBoxBlock> DownloadBlocks = Document.Descendants<DownloadsBoxBlock>().ToList();

        if (DownloadBlocks.Count == 0) return;

        // 2. Gather IDs
        List<string> Hashes = [.. DownloadBlocks.Select(b => b.Hash.ToLowerInvariant()).Distinct()];

        // 3. Batch Query downloads
        List<DownloadUrl> Candidates = await Context.DownloadUrls
            .AsNoTracking()
            .Where(d => d.SiteId == SiteId && Hashes.Contains(d.HashSha256)
                && !Context.DownloadUrlStatuses.Any(s => s.Id == d.DownloadUrlStatusId && s.Status == RejectedStatus))
            .ToListAsync(CancellationToken);
        Dictionary<string, DownloadUrl> Downloads = Candidates
            .Where(d => IsWebAddress(d.DownloadUrls))
            .GroupBy(d => d.HashSha256, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.DateCreated).ThenByDescending(d => d.Id).First(), StringComparer.Ordinal);

        // 4. Batch Query uploader usernames
        List<Guid> UploaderIds = Downloads.Values
            .Select(d => d.UploadedByUserId)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        Dictionary<Guid, string?> UserNamesById = UploaderIds.Count > 0
            ? await Context.Users
                .AsNoTracking()
                .Where(u => UploaderIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.UserName, CancellationToken)
            : [];

        // 5. Update Blocks
        foreach (DownloadsBoxBlock Block in DownloadBlocks)
        {
            if (Downloads.TryGetValue(Block.Hash.ToLowerInvariant(), out DownloadUrl? Data))
            {
                Block.CachedDownload = Data;
                if (UserNamesById.TryGetValue(Data.UploadedByUserId, out string? UserName))
                {
                    Block.UploadedByUserName = UserName;
                }
            }
        }
    }
}