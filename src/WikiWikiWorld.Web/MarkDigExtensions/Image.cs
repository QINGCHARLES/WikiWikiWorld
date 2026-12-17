using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.EntityFrameworkCore;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.RegularExpressions;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Extensions;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Data.Specifications;
using WikiWikiWorld.Web.Helpers;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// Shared AST contract implemented by image items and inline <see cref="ImageInline"/> elements for database enrichment and rendering.
/// </summary>
internal interface IImageRenderItem
{
	/// <summary>Gets the URL slug of the target file article.</summary>
	string UrlSlug { get; }

	/// <summary>Gets the optional alternate text for the image.</summary>
	string? Alt { get; }

	/// <summary>Gets the raw <c>Link=</c> value, if specified.</summary>
	string? Link { get; }

	/// <summary>Gets or sets the resolved file article revision.</summary>
	ArticleRevision? CachedArticle { get; set; }

	/// <summary>Gets or sets the resolved file revision.</summary>
	FileRevision? CachedFile { get; set; }

	/// <summary>Gets or sets the current site identifier.</summary>
	int SiteId { get; set; }
}

/// <summary>
/// A single image entry inside an <see cref="ImageBlock"/>.
/// </summary>
public sealed class ImageItem : IImageRenderItem
{
	/// <summary>Gets or initializes the URL slug of the target file article.</summary>
	public required string UrlSlug { get; init; }

	/// <summary>Gets or initializes the optional alternate text for the image.</summary>
	public string? Alt { get; init; }

	/// <summary>Gets or initializes the optional per-image caption (with inline Markdown).</summary>
	public string? Caption { get; init; }

	/// <summary>Gets or initializes the optional per-image caption placement (<c>bottom</c> or <c>top</c>).</summary>
	public string? CaptionPosition { get; init; }

	/// <summary>Gets or initializes the optional per-image attribution credit (with inline Markdown).</summary>
	public string? Credit { get; init; }

	/// <summary>Gets or initializes the optional link mode (<c>file</c> or <c>none</c>).</summary>
	public string? Link { get; init; }

	/// <summary>Gets any unrecognized property names found on this image item.</summary>
	public IReadOnlyList<string> UnknownProperties { get; init; } = [];

	/// <summary>Gets or sets the cached article revision for this image.</summary>
	public ArticleRevision? CachedArticle { get; set; }

	/// <summary>Gets or sets the cached file revision for this image.</summary>
	public FileRevision? CachedFile { get; set; }

	/// <summary>Gets or sets the site ID context for this image.</summary>
	public int SiteId { get; set; }
}

/// <summary>
/// Parsed property bag extracted from a single <c>{{Image ...}}</c> item or inline directive payload.
/// </summary>
/// <param name="UrlSlug">The trimmed target file article slug.</param>
/// <param name="Layout">The raw <c>Layout=</c> value, if provided.</param>
/// <param name="Size">The raw <c>Size=</c> value, if provided.</param>
/// <param name="Frame">The raw <c>Frame=</c> value, if provided.</param>
/// <param name="Alt">The trimmed alternate text, if non-empty.</param>
/// <param name="Caption">The trimmed caption Markdown, if non-empty.</param>
/// <param name="CaptionPosition">The raw <c>CaptionPosition=</c> value, if provided.</param>
/// <param name="Credit">The trimmed credit Markdown, if non-empty.</param>
/// <param name="Link">The raw <c>Link=</c> value, if provided.</param>
/// <param name="UnknownProperties">Unrecognized property keys in source order.</param>
internal sealed record class ParsedImageDirective(
	string UrlSlug,
	string? Layout,
	string? Size,
	string? Frame,
	string? Alt,
	string? Caption,
	string? CaptionPosition,
	string? Credit,
	string? Link,
	IReadOnlyList<string> UnknownProperties);

/// <summary>
/// Parsed result of a standalone <c>{{Image ...}}</c> block, supporting one image or a side-by-side multi-image row separated by <c>|~|</c>.
/// </summary>
/// <param name="Items">The ordered image items in the block.</param>
/// <param name="Layout">The raw container <c>Layout=</c> value, if provided.</param>
/// <param name="Size">The raw container <c>Size=</c> value, if provided.</param>
/// <param name="Frame">The raw container <c>Frame=</c> value, if provided.</param>
/// <param name="Caption">The shared caption for a multi-image block, or the single image's caption.</param>
/// <param name="CaptionPosition">The shared caption position for a multi-image block, or the single image's caption position.</param>
/// <param name="Credit">The shared credit for a multi-image block, or the single image's credit.</param>
/// <param name="Link">The container default <c>Link=</c> value, if provided.</param>
/// <param name="UnknownProperties">Unrecognized property keys on the container options.</param>
/// <param name="StraySeparators">Separator-shaped tokens other than <c>|~|</c> and <c>|#|</c>.</param>
/// <param name="EmptyItemCount">Count of empty item segments caused by leading, trailing, or consecutive <c>|~|</c> separators.</param>
/// <param name="HasItemLevelContainerOption">Whether a non-first item in a multi-image block specified a container-only property (<c>Layout</c>, <c>Size</c>, or <c>Frame</c>).</param>
internal sealed record class ParsedImageBlock(
	IReadOnlyList<ImageItem> Items,
	string? Layout,
	string? Size,
	string? Frame,
	string? Caption,
	string? CaptionPosition,
	string? Credit,
	string? Link,
	IReadOnlyList<string> UnknownProperties,
	IReadOnlyList<string> StraySeparators,
	int EmptyItemCount,
	bool HasItemLevelContainerOption);

/// <summary>
/// A standalone block element representing a wiki-hosted <c>{{Image ...}}</c> figure or side-by-side multi-image row.
/// </summary>
/// <param name="Parser">The block parser that created this node.</param>
public sealed class ImageBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>Gets the raw payload accumulated across lines before the block closes.</summary>
	internal StringBuilder RawContent { get; } = new();

	/// <summary>Gets or sets the open nested directive depth while scanning multi-line payloads.</summary>
	internal int OpenDirectiveDepth { get; set; }

	/// <summary>Gets the ordered image items contained in this block.</summary>
	public IReadOnlyList<ImageItem> Items { get; internal set; } = [];

	/// <summary>Gets the URL slug of the first image item, or an empty string when no items parsed.</summary>
	public string UrlSlug => Items.Count > 0 ? Items[0].UrlSlug : string.Empty;

	/// <summary>Gets the optional layout style (<c>center</c>, <c>aside</c>, <c>start</c>, <c>full</c>, <c>breakout</c>, or <c>max</c>).</summary>
	public string? Layout { get; internal set; }

	/// <summary>Gets the optional width preset (<c>small</c>, <c>medium</c>, or <c>large</c>).</summary>
	public string? Size { get; internal set; }

	/// <summary>Gets the optional frame treatment (<c>none</c>, <c>border</c>, <c>paper</c>, or <c>dark</c>).</summary>
	public string? Frame { get; internal set; }

	/// <summary>Gets the alternate text of the first image item.</summary>
	public string? Alt => Items.Count > 0 ? Items[0].Alt : null;

	/// <summary>Gets the shared caption for a multi-image row, or the single image's caption.</summary>
	public string? Caption { get; internal set; }

	/// <summary>Gets the shared caption placement (<c>bottom</c> or <c>top</c>), or the single image's placement.</summary>
	public string? CaptionPosition { get; internal set; }

	/// <summary>Gets the shared attribution credit for a multi-image row, or the single image's credit.</summary>
	public string? Credit { get; internal set; }

	/// <summary>Gets the optional default link mode (<c>file</c> or <c>none</c>).</summary>
	public string? Link { get; internal set; }

	/// <summary>Gets any unrecognized property names found on the container options.</summary>
	public IReadOnlyList<string> UnknownProperties { get; internal set; } = [];

	/// <summary>Gets any stray separator-shaped tokens found in a multi-image block.</summary>
	internal IReadOnlyList<string> StraySeparators { get; set; } = [];

	/// <summary>Gets the number of empty segments caused by extraneous <c>|~|</c> separators.</summary>
	internal int EmptyItemCount { get; set; }

	/// <summary>Gets whether an image item after the first declared a container-only option (<c>Layout</c>, <c>Size</c>, or <c>Frame</c>).</summary>
	internal bool HasItemLevelContainerOption { get; set; }

	/// <summary>Gets or sets the cached article revision for the first image item.</summary>
	public ArticleRevision? CachedArticle
	{
		get => Items.Count > 0 ? Items[0].CachedArticle : null;
		set
		{
			if (Items.Count > 0)
			{
				Items[0].CachedArticle = value;
			}
		}
	}

	/// <summary>Gets or sets the cached file revision for the first image item.</summary>
	public FileRevision? CachedFile
	{
		get => Items.Count > 0 ? Items[0].CachedFile : null;
		set
		{
			if (Items.Count > 0)
			{
				Items[0].CachedFile = value;
			}
		}
	}

	/// <summary>Gets or sets the site ID context for this block.</summary>
	public int SiteId { get; set; }

	/// <summary>Populates this block from a parsed block payload.</summary>
	/// <param name="Parsed">The parsed image block structure.</param>
	internal void ApplyParsed(ParsedImageBlock Parsed)
	{
		Items = Parsed.Items;
		Layout = Parsed.Layout;
		Size = Parsed.Size;
		Frame = Parsed.Frame;
		Caption = Parsed.Caption;
		CaptionPosition = Parsed.CaptionPosition;
		Credit = Parsed.Credit;
		Link = Parsed.Link;
		UnknownProperties = Parsed.UnknownProperties;
		StraySeparators = Parsed.StraySeparators;
		EmptyItemCount = Parsed.EmptyItemCount;
		HasItemLevelContainerOption = Parsed.HasItemLevelContainerOption;
	}
}

/// <summary>
/// A Markdown inline element representing an embedded image from the WikiWikiWorld database within prose.
/// </summary>
public sealed class ImageInline : LeafInline, IImageRenderItem
{
	/// <summary>Gets or initializes the URL slug of the image article.</summary>
	public required string UrlSlug { get; init; }

	/// <summary>Gets or initializes the optional layout style (e.g., <c>full</c>, <c>breakout</c>).</summary>
	public string? Layout { get; init; }

	/// <summary>Gets or initializes the optional width preset (<c>small</c>, <c>medium</c>, or <c>large</c>).</summary>
	public string? Size { get; init; }

	/// <summary>Gets or initializes the optional frame treatment (<c>none</c>, <c>border</c>, <c>paper</c>, or <c>dark</c>).</summary>
	public string? Frame { get; init; }

	/// <summary>Gets or initializes the optional caption for the image.</summary>
	public string? Caption { get; init; }

	/// <summary>Gets or initializes the optional caption placement (<c>bottom</c> or <c>top</c>).</summary>
	public string? CaptionPosition { get; init; }

	/// <summary>Gets or initializes the alternate text for the image.</summary>
	public string? Alt { get; init; }

	/// <summary>Gets or initializes the optional attribution credit for the image.</summary>
	public string? Credit { get; init; }

	/// <summary>Gets or initializes the optional link mode (<c>file</c> or <c>none</c>).</summary>
	public string? Link { get; init; }

	/// <summary>Gets any unrecognized property names found on the directive.</summary>
	public IReadOnlyList<string> UnknownProperties { get; init; } = [];

	/// <summary>Gets or sets the cached article revision for this image.</summary>
	public ArticleRevision? CachedArticle { get; set; }

	/// <summary>Gets or sets the cached file revision for this image.</summary>
	public FileRevision? CachedFile { get; set; }

	/// <summary>Gets or sets the site ID context for this image.</summary>
	public int SiteId { get; set; }
}

/// <summary>
/// Parses <c>{{Image ...}}</c> payloads consistently for standalone single-image blocks, multi-image rows, and inline occurrences.
/// </summary>
internal static partial class ImageDirectiveParser
{
	internal const string MarkerName = "{{Image";
	internal const string MarkerStart = "{{Image ";
	internal const int MaxRecommendedRowItems = 3;

	private static readonly FrozenSet<string> AllowedLayouts =
		FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "center", "aside", "start", "full", "breakout", "max");

	private static readonly FrozenSet<string> AllowedSizes =
		FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "small", "medium", "large");

	private static readonly FrozenSet<string> AllowedFrames =
		FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "none", "border", "paper", "dark");

	private static readonly FrozenSet<string> AllowedLinks =
		FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "file", "none");

	private static readonly FrozenSet<string> AllowedCaptionPositions =
		FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "bottom", "top");

	/// <summary>
	/// Parses the inner payload of a standalone <c>{{Image ...}}</c> block, supporting either one image
	/// or multiple <c>|~|</c>-separated images with optional leading container options.
	/// </summary>
	/// <param name="Payload">The raw directive payload between <c>{{Image</c> and <c>}}</c>.</param>
	/// <param name="ParsedBlock">The parsed block structure when at least one valid image slug was found.</param>
	/// <returns><see langword="true"/> when at least one image item was parsed; otherwise, <see langword="false"/>.</returns>
	internal static bool TryParseBlockPayload(string Payload, [NotNullWhen(true)] out ParsedImageBlock? ParsedBlock)
	{
		ParsedBlock = null;
		if (string.IsNullOrWhiteSpace(Payload))
		{
			return false;
		}

		List<string> RawItems = SplitItems(Payload);
		if (RawItems.Count == 1)
		{
			if (!TryParsePayload(RawItems[0], out ParsedImageDirective? Single))
			{
				return false;
			}

			ImageItem SingleItem = new()
			{
				UrlSlug = Single.UrlSlug,
				Alt = Single.Alt,
				Caption = Single.Caption,
				CaptionPosition = Single.CaptionPosition,
				Credit = Single.Credit,
				Link = Single.Link
			};

			ParsedBlock = new ParsedImageBlock(
				[SingleItem],
				Single.Layout,
				Single.Size,
				Single.Frame,
				Single.Caption,
				Single.CaptionPosition,
				Single.Credit,
				Single.Link,
				Single.UnknownProperties,
				DirectiveSyntax.FindStraySeparators(Payload),
				0,
				false);
			return true;
		}

		string? BlockLayout = null;
		string? BlockSize = null;
		string? BlockFrame = null;
		string? BlockCaption = null;
		string? BlockCaptionPosition = null;
		string? BlockCredit = null;
		string? BlockLink = null;
		List<string> BlockUnknown = [];
		List<ImageItem> Items = [];
		int EmptyItemCount = 0;
		bool HasItemLevelContainerOption = false;

		int FirstImageIndex = 0;
		string FirstSegment = RawItems[0].Trim();
		if (string.IsNullOrWhiteSpace(FirstSegment))
		{
			// Allow a leading '|~|' right after '{{Image' without counting it as an error when followed by items.
			FirstImageIndex = 1;
		}
		else if (IsGroupOptionsSegment(FirstSegment))
		{
			ParseGroupOptions(
				FirstSegment,
				out BlockLayout,
				out BlockSize,
				out BlockFrame,
				out BlockCaption,
				out BlockCaptionPosition,
				out BlockCredit,
				out BlockLink,
				BlockUnknown);
			FirstImageIndex = 1;
		}

		for (int i = FirstImageIndex; i < RawItems.Count; i++)
		{
			string Segment = RawItems[i].Trim();
			if (string.IsNullOrWhiteSpace(Segment))
			{
				EmptyItemCount++;
				continue;
			}

			if (!TryParsePayload(Segment, out ParsedImageDirective? ParsedItem))
			{
				EmptyItemCount++;
				continue;
			}

			// If no separate leading options line was written, allow Layout/Size/Frame on the first item to configure the row.
			if (Items.Count == 0 && FirstImageIndex == 0)
			{
				BlockLayout ??= ParsedItem.Layout;
				BlockSize ??= ParsedItem.Size;
				BlockFrame ??= ParsedItem.Frame;
			}
			else if (ParsedItem.Layout is not null || ParsedItem.Size is not null || ParsedItem.Frame is not null)
			{
				HasItemLevelContainerOption = true;
			}

			Items.Add(new ImageItem
			{
				UrlSlug = ParsedItem.UrlSlug,
				Alt = ParsedItem.Alt,
				Caption = ParsedItem.Caption,
				CaptionPosition = ParsedItem.CaptionPosition,
				Credit = ParsedItem.Credit,
				Link = ParsedItem.Link,
				UnknownProperties = ParsedItem.UnknownProperties
			});
		}

		if (Items.Count == 0)
		{
			return false;
		}

		// If a leading options line was followed by only one image item, lift item fields onto the block for single-image rendering.
		if (Items.Count == 1 && FirstImageIndex == 1)
		{
			ImageItem Only = Items[0];
			BlockCaption ??= Only.Caption;
			BlockCaptionPosition ??= Only.CaptionPosition;
			BlockCredit ??= Only.Credit;
			BlockLink ??= Only.Link;
		}

		ParsedBlock = new ParsedImageBlock(
			Items,
			BlockLayout,
			BlockSize,
			BlockFrame,
			BlockCaption,
			BlockCaptionPosition,
			BlockCredit,
			BlockLink,
			BlockUnknown,
			DirectiveSyntax.FindStraySeparators(Payload),
			EmptyItemCount,
			HasItemLevelContainerOption);
		return true;
	}

	/// <summary>
	/// Parses the inner payload of one image item (or an inline <c>{{Image ...}}</c> directive) into structured options.
	/// </summary>
	/// <param name="Payload">The raw item payload starting with the file slug.</param>
	/// <param name="Directive">The parsed directive when the slug is non-empty.</param>
	/// <returns><see langword="true"/> when a non-empty file slug was present; otherwise, <see langword="false"/>.</returns>
	internal static bool TryParsePayload(string Payload, [NotNullWhen(true)] out ParsedImageDirective? Directive)
	{
		Directive = null;
		string[] Segments = [.. DirectiveSyntax.SplitProperties(Payload)];
		if (Segments.Length == 0)
		{
			return false;
		}

		string UrlSlug = Segments[0].Trim();
		if (string.IsNullOrWhiteSpace(UrlSlug))
		{
			return false;
		}

		string? Layout = null;
		string? Size = null;
		string? Frame = null;
		string? Alt = null;
		string? Caption = null;
		string? CaptionPosition = null;
		string? Credit = null;
		string? Link = null;
		List<string> UnknownProperties = [];

		for (int i = 1; i < Segments.Length; i++)
		{
			ParsePropertySegment(
				Segments[i],
				ref Layout,
				ref Size,
				ref Frame,
				ref Alt,
				ref Caption,
				ref CaptionPosition,
				ref Credit,
				ref Link,
				UnknownProperties,
				AllowAlt: true);
		}

		Directive = new ParsedImageDirective(
			UrlSlug,
			Layout,
			Size,
			Frame,
			Alt,
			Caption,
			CaptionPosition,
			Credit,
			Link,
			UnknownProperties);
		return true;
	}

	/// <summary>
	/// Splits a multi-image payload on top-level <c>|~|</c> item separators, ignoring nested directives,
	/// backslash escapes, and backtick code spans.
	/// </summary>
	/// <param name="Payload">The raw directive payload.</param>
	/// <returns>The item segments in source order.</returns>
	internal static List<string> SplitItems(string Payload)
	{
		List<string> Items = [];
		int Depth = 0;
		int Start = 0;
		for (int i = 0; i < Payload.Length; i++)
		{
			if (Payload[i] == '\\')
			{
				i++;
				continue;
			}
			if (Payload[i] == '`')
			{
				int OpeningEnd = i;
				while (OpeningEnd < Payload.Length && Payload[OpeningEnd] == '`') OpeningEnd++;
				int RunLength = OpeningEnd - i;
				int Search = OpeningEnd;
				bool Closed = false;
				while (Search < Payload.Length)
				{
					if (Payload[Search] == '`')
					{
						int CloseStart = Search;
						while (Search < Payload.Length && Payload[Search] == '`') Search++;
						if (Search - CloseStart == RunLength)
						{
							i = Search - 1;
							Closed = true;
							break;
						}
						continue;
					}
					Search++;
				}
				if (!Closed)
				{
					i = OpeningEnd - 1;
				}
				continue;
			}
			if (Payload.AsSpan(i).StartsWith("{{", StringComparison.Ordinal))
			{
				Depth++;
				i++;
				continue;
			}
			if (Payload.AsSpan(i).StartsWith("}}", StringComparison.Ordinal))
			{
				if (Depth > 0) Depth--;
				i++;
				continue;
			}
			if (Depth == 0 && Payload.AsSpan(i).StartsWith("|~|", StringComparison.Ordinal))
			{
				Items.Add(Payload[Start..i]);
				Start = i + 3;
				i += 2;
			}
		}
		Items.Add(Payload[Start..]);
		return Items;
	}

	/// <summary>
	/// Determines whether the leading segment of a multi-image block is a group-options header (<c>Key=Value</c>)
	/// rather than an image file slug.
	/// </summary>
	/// <param name="Segment">The trimmed first segment before the first <c>|~|</c>.</param>
	/// <returns><see langword="true"/> when the first property token contains a key-value assignment.</returns>
	private static bool IsGroupOptionsSegment(string Segment)
	{
		string FirstProperty = DirectiveSyntax.SplitProperties(Segment).FirstOrDefault()?.Trim() ?? string.Empty;
		int EqualsIndex = FirstProperty.IndexOf('=');
		if (EqualsIndex <= 0)
		{
			return false;
		}

		string KeyCandidate = FirstProperty[..EqualsIndex].Trim();
		return !KeyCandidate.Contains(':') && !KeyCandidate.Contains('/');
	}

	/// <summary>Parses a leading group-options segment into container-level settings.</summary>
	private static void ParseGroupOptions(
		string Segment,
		out string? Layout,
		out string? Size,
		out string? Frame,
		out string? Caption,
		out string? CaptionPosition,
		out string? Credit,
		out string? Link,
		List<string> UnknownProperties)
	{
		Layout = null;
		Size = null;
		Frame = null;
		string? IgnoredAlt = null;
		Caption = null;
		CaptionPosition = null;
		Credit = null;
		Link = null;

		foreach (string Part in DirectiveSyntax.SplitProperties(Segment))
		{
			ParsePropertySegment(
				Part,
				ref Layout,
				ref Size,
				ref Frame,
				ref IgnoredAlt,
				ref Caption,
				ref CaptionPosition,
				ref Credit,
				ref Link,
				UnknownProperties,
				AllowAlt: false);
		}
	}

	/// <summary>Parses one property segment (including legacy bare-pipe sub-properties) into the supplied option slots.</summary>
	private static void ParsePropertySegment(
		string Segment,
		ref string? Layout,
		ref string? Size,
		ref string? Frame,
		ref string? Alt,
		ref string? Caption,
		ref string? CaptionPosition,
		ref string? Credit,
		ref string? Link,
		List<string> UnknownProperties,
		bool AllowAlt)
	{
		// Preserve legacy bare '|' property separators only when followed by a recognized Key= assignment.
		string[] SubProperties = LegacyPropertySeparatorRegex().Split(Segment);
		foreach (string RawProperty in SubProperties)
		{
			int EqualsIndex = RawProperty.IndexOf('=');
			if (EqualsIndex <= 0)
			{
				continue;
			}

			string Key = RawProperty[..EqualsIndex].Trim();
			string Value = RawProperty[(EqualsIndex + 1)..].Trim();

			if (Key.Equals("Layout", StringComparison.OrdinalIgnoreCase))
			{
				Layout = Value;
			}
			else if (Key.Equals("Size", StringComparison.OrdinalIgnoreCase))
			{
				Size = Value;
			}
			else if (Key.Equals("Frame", StringComparison.OrdinalIgnoreCase))
			{
				Frame = Value;
			}
			else if (AllowAlt && Key.Equals("Alt", StringComparison.OrdinalIgnoreCase))
			{
				Alt = string.IsNullOrWhiteSpace(Value) ? null : Value;
			}
			else if (Key.Equals("Caption", StringComparison.OrdinalIgnoreCase))
			{
				Caption = string.IsNullOrWhiteSpace(Value) ? null : Value;
			}
			else if (Key.Equals("CaptionPosition", StringComparison.OrdinalIgnoreCase))
			{
				CaptionPosition = Value;
			}
			else if (Key.Equals("Credit", StringComparison.OrdinalIgnoreCase))
			{
				Credit = string.IsNullOrWhiteSpace(Value) ? null : Value;
			}
			else if (Key.Equals("Link", StringComparison.OrdinalIgnoreCase))
			{
				Link = Value;
			}
			else
			{
				UnknownProperties.Add(Key);
			}
		}
	}

	/// <summary>Normalizes the layout token, defaulting to <c>center</c> when omitted or invalid.</summary>
	/// <param name="RawLayout">The authored <c>Layout=</c> value.</param>
	/// <returns>The normalized lowercase layout token.</returns>
	internal static string ResolveLayout(string? RawLayout)
		=> !string.IsNullOrWhiteSpace(RawLayout) && AllowedLayouts.Contains(RawLayout.Trim())
			? RawLayout.Trim().ToLowerInvariant()
			: "center";

	/// <summary>Normalizes the layout token for a multi-image row, falling back to <c>center</c> for margin floats.</summary>
	/// <param name="RawLayout">The authored <c>Layout=</c> value.</param>
	/// <returns>The normalized row layout (<c>center</c>, <c>full</c>, <c>breakout</c>, or <c>max</c>).</returns>
	internal static string ResolveRowLayout(string? RawLayout)
	{
		string Resolved = ResolveLayout(RawLayout);
		return Resolved is "aside" or "start" ? "center" : Resolved;
	}

	/// <summary>Normalizes the size token when valid for the resolved layout.</summary>
	/// <param name="RawSize">The authored <c>Size=</c> value.</param>
	/// <param name="ResolvedLayout">The normalized layout token.</param>
	/// <returns>The normalized lowercase size token, <c>medium</c> for <c>aside</c>/<c>start</c> when omitted, or <see langword="null"/>.</returns>
	internal static string? ResolveSize(string? RawSize, string ResolvedLayout)
	{
		if (ResolvedLayout is "full" or "breakout" or "max")
		{
			return null;
		}

		if (!string.IsNullOrWhiteSpace(RawSize) && AllowedSizes.Contains(RawSize.Trim()))
		{
			return RawSize.Trim().ToLowerInvariant();
		}

		return ResolvedLayout is "aside" or "start" ? "medium" : null;
	}

	/// <summary>Normalizes the frame token, defaulting to <c>none</c> when omitted or invalid.</summary>
	/// <param name="RawFrame">The authored <c>Frame=</c> value.</param>
	/// <returns>The normalized lowercase frame token.</returns>
	internal static string ResolveFrame(string? RawFrame)
		=> !string.IsNullOrWhiteSpace(RawFrame) && AllowedFrames.Contains(RawFrame.Trim())
			? RawFrame.Trim().ToLowerInvariant()
			: "none";

	/// <summary>Normalizes the link token, defaulting to <c>file</c> when omitted or invalid.</summary>
	/// <param name="RawLink">The authored <c>Link=</c> value.</param>
	/// <returns>The normalized lowercase link token (<c>file</c> or <c>none</c>).</returns>
	internal static string ResolveLink(string? RawLink)
		=> !string.IsNullOrWhiteSpace(RawLink) && AllowedLinks.Contains(RawLink.Trim())
			? RawLink.Trim().ToLowerInvariant()
			: "file";

	/// <summary>Normalizes the caption position token, defaulting to <c>bottom</c> when omitted or invalid.</summary>
	/// <param name="RawCaptionPosition">The authored <c>CaptionPosition=</c> value.</param>
	/// <returns>The normalized lowercase caption position (<c>bottom</c> or <c>top</c>).</returns>
	internal static string ResolveCaptionPosition(string? RawCaptionPosition)
		=> !string.IsNullOrWhiteSpace(RawCaptionPosition) && AllowedCaptionPositions.Contains(RawCaptionPosition.Trim())
			? RawCaptionPosition.Trim().ToLowerInvariant()
			: "bottom";

	/// <summary>Checks whether a caption position value is valid.</summary>
	/// <param name="Value">The authored caption position value.</param>
	/// <returns><see langword="true"/> when the value is recognized; otherwise, <see langword="false"/>.</returns>
	internal static bool IsValidCaptionPosition(string Value) => AllowedCaptionPositions.Contains(Value.Trim());

	/// <summary>Checks whether a layout value is valid.</summary>
	/// <param name="Value">The authored layout value.</param>
	/// <returns><see langword="true"/> when the value is recognized; otherwise, <see langword="false"/>.</returns>
	internal static bool IsValidLayout(string Value) => AllowedLayouts.Contains(Value.Trim());

	/// <summary>Checks whether a size value is valid.</summary>
	/// <param name="Value">The authored size value.</param>
	/// <returns><see langword="true"/> when the value is recognized; otherwise, <see langword="false"/>.</returns>
	internal static bool IsValidSize(string Value) => AllowedSizes.Contains(Value.Trim());

	/// <summary>Checks whether a frame value is valid.</summary>
	/// <param name="Value">The authored frame value.</param>
	/// <returns><see langword="true"/> when the value is recognized; otherwise, <see langword="false"/>.</returns>
	internal static bool IsValidFrame(string Value) => AllowedFrames.Contains(Value.Trim());

	/// <summary>Checks whether a link value is valid.</summary>
	/// <param name="Value">The authored link value.</param>
	/// <returns><see langword="true"/> when the value is recognized; otherwise, <see langword="false"/>.</returns>
	internal static bool IsValidLink(string Value) => AllowedLinks.Contains(Value.Trim());

	/// <summary>
	/// Matches a bare <c>|</c> separator only when followed by a recognized image property assignment,
	/// preserving legacy syntax without splitting literal pipes inside captions or credits.
	/// </summary>
	[GeneratedRegex(@"\|(?=\s*(?:Layout|Size|Frame|Alt|CaptionPosition|Caption|Credit|Link|Type)\s*=)", RegexOptions.IgnoreCase)]
	private static partial Regex LegacyPropertySeparatorRegex();
}

/// <summary>
/// Parses standalone single-line and multi-line <c>{{Image ...}}</c> blocks as figures so they are never wrapped in <c>&lt;p&gt;</c> tags.
/// </summary>
public sealed class ImageBlockParser : BlockParser
{
	/// <summary>Initializes a new instance of the <see cref="ImageBlockParser"/> class.</summary>
	public ImageBlockParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		ArgumentNullException.ThrowIfNull(Processor);
		if (Processor.IsCodeIndent)
		{
			return BlockState.None;
		}

		StringSlice Slice = Processor.Line;
		if (!Slice.Match(ImageDirectiveParser.MarkerName))
		{
			return BlockState.None;
		}

		int AfterName = Slice.Start + ImageDirectiveParser.MarkerName.Length;
		if (AfterName <= Slice.End && !char.IsWhiteSpace(Slice.Text[AfterName]))
		{
			return BlockState.None;
		}

		string LineText = Slice.Text[Slice.Start..(Slice.End + 1)];
		int PayloadStart = ImageDirectiveParser.MarkerName.Length;
		int Depth = 0;
		int CloseIndex = DirectiveSyntax.FindClosingDelimiter(LineText, PayloadStart, ref Depth);

		if (CloseIndex >= 0)
		{
			// Trailing prose on the same line means this is an inline image inside a paragraph.
			if (!string.IsNullOrWhiteSpace(LineText[(CloseIndex + 2)..]))
			{
				return BlockState.None;
			}

			string Payload = LineText[PayloadStart..CloseIndex];
			if (!ImageDirectiveParser.TryParseBlockPayload(Payload, out ParsedImageBlock? Parsed))
			{
				return BlockState.None;
			}

			ImageBlock SingleLineBlock = new(this)
			{
				Line = Processor.LineIndex,
				Column = Processor.Column
			};
			SingleLineBlock.ApplyParsed(Parsed);

			Processor.NewBlocks.Push(SingleLineBlock);
			Processor.Line.Start = Processor.Line.End + 1;
			return BlockState.BreakDiscard;
		}

		ImageBlock MultiLineBlock = new(this)
		{
			Line = Processor.LineIndex,
			Column = Processor.Column,
			OpenDirectiveDepth = Depth
		};
		string FirstLineRemainder = LineText[PayloadStart..];
		if (!string.IsNullOrWhiteSpace(FirstLineRemainder))
		{
			MultiLineBlock.RawContent.AppendLine(FirstLineRemainder);
		}

		Processor.NewBlocks.Push(MultiLineBlock);
		Processor.Line.Start = Processor.Line.End + 1;
		return BlockState.ContinueDiscard;
	}

	/// <inheritdoc/>
	public override BlockState TryContinue(BlockProcessor Processor, Block CurrentBlock)
	{
		ArgumentNullException.ThrowIfNull(Processor);
		ImageBlock Block = CurrentBlock as ImageBlock ?? throw new InvalidOperationException("Block is not an ImageBlock.");

		string Line = Processor.Line.ToString();
		int Depth = Block.OpenDirectiveDepth;
		int CloseIndex = DirectiveSyntax.FindClosingDelimiter(Line, 0, ref Depth);
		Block.OpenDirectiveDepth = Depth;

		if (CloseIndex >= 0)
		{
			if (CloseIndex > 0)
			{
				Block.RawContent.AppendLine(Line[..CloseIndex]);
			}

			Processor.Line.Start = Processor.Line.End + 1;
			return BlockState.BreakDiscard;
		}

		Block.RawContent.AppendLine(Line);
		Processor.Line.Start = Processor.Line.End + 1;
		return BlockState.ContinueDiscard;
	}

	/// <inheritdoc/>
	public override bool Close(BlockProcessor Processor, Block Block)
	{
		if (Block is ImageBlock Image && Image.Items.Count == 0 && Image.RawContent.Length > 0)
		{
			if (ImageDirectiveParser.TryParseBlockPayload(Image.RawContent.ToString(), out ParsedImageBlock? Parsed))
			{
				Image.ApplyParsed(Parsed);
			}
		}

		return true;
	}
}

/// <summary>
/// Parses the <c>{{Image ...}}</c> inline syntax when an image directive appears inside prose.
/// </summary>
public sealed class ImageInlineParser : InlineParser
{
	/// <summary>Initializes a new instance of the <see cref="ImageInlineParser"/> class.</summary>
	public ImageInlineParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override bool Match(InlineProcessor Processor, ref StringSlice Slice)
	{
		ArgumentNullException.ThrowIfNull(Processor);

		if (!Slice.Match(ImageDirectiveParser.MarkerStart))
		{
			return false;
		}

		int PayloadStart = Slice.Start + ImageDirectiveParser.MarkerStart.Length;
		int EndPos = DirectiveSyntax.FindClosingDelimiter(Slice.Text, PayloadStart);
		if (EndPos < 0 || EndPos + 1 > Slice.End)
		{
			return false;
		}

		string Payload = Slice.Text[PayloadStart..EndPos];
		if (!ImageDirectiveParser.TryParsePayload(Payload, out ParsedImageDirective? Parsed))
		{
			return false;
		}

		int InlineStart = Processor.GetSourcePosition(Slice.Start, out int Line, out int Column);
		Processor.Inline = new ImageInline
		{
			Span = new SourceSpan(InlineStart, InlineStart + (EndPos + 1 - Slice.Start)),
			Line = Line,
			Column = Column,
			UrlSlug = Parsed.UrlSlug,
			Layout = Parsed.Layout,
			Size = Parsed.Size,
			Frame = Parsed.Frame,
			Alt = Parsed.Alt,
			Caption = Parsed.Caption,
			CaptionPosition = Parsed.CaptionPosition,
			Credit = Parsed.Credit,
			Link = Parsed.Link,
			UnknownProperties = Parsed.UnknownProperties
		};

		Slice.Start = EndPos + 2;
		return true;
	}
}

/// <summary>
/// Shared rendering helpers for <see cref="ImageBlockRenderer"/> and <see cref="ImageInlineRenderer"/>.
/// </summary>
internal static class ImageRenderHelper
{
	/// <summary>Writes the missing-image fallback <c>&lt;img&gt;</c> and diagnostic comment.</summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Item">The unresolved image item.</param>
	internal static void WriteMissingImage(HtmlRenderer Renderer, IImageRenderItem Item)
	{
		if (Item.CachedArticle is null)
		{
			Renderer.Write($"<!-- Article not found for UrlSlug: {WebUtility.HtmlEncode(Item.UrlSlug)} -->");
		}
		else if (Item.CachedArticle.CanonicalFileId is null)
		{
			Renderer.Write($"<!-- Article has no CanonicalFileId: {WebUtility.HtmlEncode(Item.UrlSlug)} -->");
		}
		else
		{
			Renderer.Write($"<!-- File not found for CanonicalFileId: {Item.CachedArticle.CanonicalFileId} -->");
		}

		Renderer.Write($"<img src=\"/sitefiles/{Item.SiteId.ToString(CultureInfo.InvariantCulture)}/missing-image.png\" alt=\"{WebUtility.HtmlEncode(SharedResource.Text("Missing Image"))}\" loading=\"lazy\" decoding=\"async\" />");
	}

	/// <summary>Writes the resolved <c>&lt;img&gt;</c> tag, optionally wrapped in a link to the file article.</summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Item">The resolved image item.</param>
	/// <param name="Article">The resolved file article.</param>
	/// <param name="File">The resolved current file revision.</param>
	/// <param name="Sizes">
	/// The <c>sizes</c> value describing how wide the image is shown, from <see cref="BuildSizes"/> or <see cref="BuildRowItemSizes"/>;
	/// it lets the browser pick a display size from the <c>srcset</c> instead of downloading the original.
	/// </param>
	/// <param name="DefaultLinkMode">Optional container-level <c>Link=</c> fallback when the item does not specify its own.</param>
	/// <param name="ExtraCssClass">Optional CSS class for inline compatibility.</param>
	internal static void WriteResolvedImage(
		HtmlRenderer Renderer,
		IImageRenderItem Item,
		ArticleRevision Article,
		FileRevision File,
		string Sizes,
		string? DefaultLinkMode = null,
		string? ExtraCssClass = null)
	{
		string ImageUrl = ImageUrlHelper.BuildImageUrl(Item.SiteId, File.CanonicalFileId, File.Id, File.Filename);
		string? SrcSet = ImageUrlHelper.BuildSrcSet(Item.SiteId, File.CanonicalFileId, File.Id, File.Filename, File.ImageWidthPixels);
		string AltText = Item.Alt ?? Article.Title;
		string LinkMode = ImageDirectiveParser.ResolveLink(Item.Link ?? DefaultLinkMode);

		if (LinkMode != "none")
		{
			string FileArticlePath = ArticleUrlHelper.BuildArticlePath(Article);
			Renderer.Write($"<a class=\"article-image__link\" href=\"{WebUtility.HtmlEncode(FileArticlePath)}\">");
		}

		Renderer.Write($"<img src=\"{WebUtility.HtmlEncode(ImageUrl)}\" alt=\"{WebUtility.HtmlEncode(AltText)}\"");
		if (SrcSet is not null)
		{
			Renderer.Write($" srcset=\"{WebUtility.HtmlEncode(SrcSet)}\" sizes=\"{WebUtility.HtmlEncode(Sizes)}\"");
		}
		if (File.ImageWidthPixels is > 0 && File.ImageHeightPixels is > 0)
		{
			Renderer.Write($" width=\"{File.ImageWidthPixels.Value.ToString(CultureInfo.InvariantCulture)}\"");
			Renderer.Write($" height=\"{File.ImageHeightPixels.Value.ToString(CultureInfo.InvariantCulture)}\"");
		}
		if (!string.IsNullOrEmpty(ExtraCssClass))
		{
			Renderer.Write($" class=\"{ExtraCssClass}\"");
		}
		Renderer.Write(" loading=\"lazy\" decoding=\"async\" />");

		if (LinkMode != "none")
		{
			Renderer.Write("</a>");
		}
	}

	/// <summary>
	/// Builds the <c>sizes</c> value for a standalone image from its layout and width preset, matching the widths in
	/// <c>media.css</c> (<c>65ch</c> is treated as about 40rem). It starts with <c>auto</c>, which browsers that support
	/// it on lazy images replace with the real laid-out width; the rest is the fallback for other browsers.
	/// </summary>
	/// <param name="Layout">The normalized layout token from <see cref="ImageDirectiveParser.ResolveLayout"/>.</param>
	/// <param name="Size">The normalized size preset from <see cref="ImageDirectiveParser.ResolveSize"/>, if any.</param>
	/// <returns>The <c>sizes</c> attribute value.</returns>
	internal static string BuildSizes(string Layout, string? Size) => (Layout, Size) switch
	{
		(_, "small") => "auto, (max-width: 13rem) 100vw, 13rem",
		(_, "medium") => "auto, (max-width: 20rem) 100vw, 20rem",
		(_, "large") => "auto, (max-width: 30rem) 100vw, 30rem",
		("breakout", _) => "auto, (max-width: 56rem) 100vw, 56rem",
		("max", _) => "auto, (max-width: 80rem) 100vw, 80rem",
		_ => InlineSizes
	};

	/// <summary>
	/// Builds the <c>sizes</c> value for one item inside a multi-image row, dividing the row's desktop width by the item count.
	/// </summary>
	/// <param name="Layout">The normalized row layout (<c>center</c>, <c>full</c>, <c>breakout</c>, or <c>max</c>).</param>
	/// <param name="Size">The normalized size preset, if any.</param>
	/// <param name="ItemCount">The number of images in the row.</param>
	/// <returns>The <c>sizes</c> attribute value for each image in the row.</returns>
	internal static string BuildRowItemSizes(string Layout, string? Size, int ItemCount)
	{
		int TotalRem = (Layout, Size) switch
		{
			(_, "small") => 13,
			(_, "medium") => 20,
			(_, "large") => 30,
			("breakout", _) => 56,
			("max", _) => 80,
			_ => 40
		};
		int PerItemRem = Math.Max(10, (int)Math.Ceiling((double)TotalRem / Math.Max(1, ItemCount)));
		return $"auto, (max-width: 44rem) 100vw, {PerItemRem.ToString(CultureInfo.InvariantCulture)}rem";
	}

	/// <summary>The <c>sizes</c> value for inline images and images as wide as the article column.</summary>
	internal const string InlineSizes = "auto, (max-width: 40rem) 100vw, 40rem";
}

/// <summary>
/// Renders a standalone <see cref="ImageBlock"/> as a semantic <c>&lt;figure class="article-image ..."&gt;</c>,
/// or a side-by-side row of sub-figures when multiple items are present.
/// </summary>
/// <param name="InlinePipeline">The restricted inline Markdown pipeline for captions and credits.</param>
public sealed class ImageBlockRenderer(MarkdownPipeline InlinePipeline) : HtmlObjectRenderer<ImageBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, ImageBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		if (Block.Items.Count == 0)
		{
			return;
		}

		if (Block.Items.Count == 1)
		{
			WriteSingleImage(Renderer, Block, Block.Items[0]);
			return;
		}

		WriteImageRow(Renderer, Block);
	}

	/// <summary>Renders a single-image figure using the standard <c>.article-image</c> markup.</summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Block">The enclosing image block.</param>
	/// <param name="Item">The sole image item.</param>
	private void WriteSingleImage(HtmlRenderer Renderer, ImageBlock Block, ImageItem Item)
	{
		string Layout = ImageDirectiveParser.ResolveLayout(Block.Layout);
		string? Size = ImageDirectiveParser.ResolveSize(Block.Size, Layout);
		string Frame = ImageDirectiveParser.ResolveFrame(Block.Frame);
		bool CaptionOnTop = !string.IsNullOrWhiteSpace(Block.Caption) &&
			ImageDirectiveParser.ResolveCaptionPosition(Block.CaptionPosition) == "top";

		Renderer.Write($"<figure class=\"article-image article-image--{Layout}");
		if (Size is not null)
		{
			Renderer.Write($" article-image--{Size}");
		}
		if (Frame != "none")
		{
			Renderer.Write($" article-image--frame-{Frame}");
		}
		if (CaptionOnTop)
		{
			Renderer.Write(" article-image--caption-top");
		}
		Renderer.Write("\">");

		if (CaptionOnTop)
		{
			MediaCaptionRenderer.WriteAbove(Renderer, Block.Caption!, InlinePipeline, "article-image");
		}

		Renderer.Write("<div class=\"article-image__media\">");
		if (Item.CachedArticle is { CanonicalFileId: not null } Article && Item.CachedFile is { } File)
		{
			ImageRenderHelper.WriteResolvedImage(Renderer, Item, Article, File, ImageRenderHelper.BuildSizes(Layout, Size), Block.Link);
		}
		else
		{
			ImageRenderHelper.WriteMissingImage(Renderer, Item);
		}
		Renderer.Write("</div>");

		MediaCaptionRenderer.WriteBelow(Renderer, CaptionOnTop ? null : Block.Caption, Block.Credit,
			CaptionOnTop, InlinePipeline, "article-image");

		Renderer.WriteLine("</figure>");
	}

	/// <summary>Renders a side-by-side multi-image row with aspect-ratio-matched heights and optional shared or per-image captions/credits.</summary>
	/// <param name="Renderer">The HTML renderer.</param>
	/// <param name="Block">The multi-image block.</param>
	private void WriteImageRow(HtmlRenderer Renderer, ImageBlock Block)
	{
		string Layout = ImageDirectiveParser.ResolveRowLayout(Block.Layout);
		string? Size = ImageDirectiveParser.ResolveSize(Block.Size, Layout);
		string Frame = ImageDirectiveParser.ResolveFrame(Block.Frame);
		bool SharedCaptionOnTop = !string.IsNullOrWhiteSpace(Block.Caption) &&
			ImageDirectiveParser.ResolveCaptionPosition(Block.CaptionPosition) == "top";

		Renderer.Write($"<figure class=\"article-image article-image--{Layout} article-image--row");
		if (Size is not null)
		{
			Renderer.Write($" article-image--{Size}");
		}
		if (Frame != "none")
		{
			Renderer.Write($" article-image--frame-{Frame}");
		}
		if (SharedCaptionOnTop)
		{
			Renderer.Write(" article-image--caption-top");
		}
		Renderer.Write("\">");

		if (SharedCaptionOnTop)
		{
			MediaCaptionRenderer.WriteAbove(Renderer, Block.Caption!, InlinePipeline, "article-image");
		}

		string ItemSizes = ImageRenderHelper.BuildRowItemSizes(Layout, Size, Block.Items.Count);
		Renderer.Write("<div class=\"article-image__row\">");
		foreach (ImageItem Item in Block.Items)
		{
			double AspectRatio = Item.CachedFile is { ImageWidthPixels: > 0 and var Width, ImageHeightPixels: > 0 and var Height }
				? Math.Clamp((double)Width / Height, 0.25, 4.0)
				: 1.0;

			bool ItemCaptionOnTop = !string.IsNullOrWhiteSpace(Item.Caption) &&
				ImageDirectiveParser.ResolveCaptionPosition(Item.CaptionPosition ?? Block.CaptionPosition) == "top";

			Renderer.Write("<figure class=\"article-image__item");
			if (ItemCaptionOnTop)
			{
				Renderer.Write(" article-image__item--caption-top");
			}
			Renderer.Write($"\" style=\"--article-image-ratio: {AspectRatio.ToString("0.####", CultureInfo.InvariantCulture)}\">");

			if (ItemCaptionOnTop)
			{
				MediaCaptionRenderer.WriteAbove(Renderer, Item.Caption!, InlinePipeline, "article-image");
			}

			Renderer.Write("<div class=\"article-image__media\">");
			if (Item.CachedArticle is { CanonicalFileId: not null } Article && Item.CachedFile is { } File)
			{
				ImageRenderHelper.WriteResolvedImage(Renderer, Item, Article, File, ItemSizes, Block.Link);
			}
			else
			{
				ImageRenderHelper.WriteMissingImage(Renderer, Item);
			}
			Renderer.Write("</div>");

			MediaCaptionRenderer.WriteBelow(Renderer, ItemCaptionOnTop ? null : Item.Caption, Item.Credit,
				ItemCaptionOnTop, InlinePipeline, "article-image");

			Renderer.Write("</figure>");
		}
		Renderer.Write("</div>");

		MediaCaptionRenderer.WriteBelow(Renderer, SharedCaptionOnTop ? null : Block.Caption, Block.Credit,
			SharedCaptionOnTop, InlinePipeline, "article-image");

		Renderer.WriteLine("</figure>");
	}
}

/// <summary>
/// Renders an inline <see cref="ImageInline"/> within prose without emitting block <c>&lt;figure&gt;</c> tags.
/// </summary>
public sealed class ImageInlineRenderer : HtmlObjectRenderer<ImageInline>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, ImageInline InlineElement)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(InlineElement);

		if (InlineElement.CachedArticle is not { CanonicalFileId: not null } Article || InlineElement.CachedFile is not { } File)
		{
			ImageRenderHelper.WriteMissingImage(Renderer, InlineElement);
			return;
		}

		string? CssClass = InlineElement.Layout?.Trim().ToLowerInvariant() switch
		{
			"full" => "full",
			"breakout" => "breakout",
			"max" => "max",
			_ => null
		};

		ImageRenderHelper.WriteResolvedImage(Renderer, InlineElement, Article, File, ImageRenderHelper.InlineSizes, ExtraCssClass: CssClass);
	}
}

/// <summary>
/// A Markdig extension that adds support for embedding wiki-hosted <c>{{Image ...}}</c> figures, side-by-side image rows, and inline images.
/// </summary>
/// <param name="ApprovedDomains">External domains covered by the site's approved-link policy for captions and credits.</param>
public sealed class ImageExtension(IReadOnlyList<string>? ApprovedDomains = null) : IMarkdownExtension
{
	private readonly MarkdownPipeline CaptionPipeline = MediaCaptionRenderer.CreatePipeline(ApprovedDomains);

	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);

		if (!Pipeline.BlockParsers.Contains<ImageBlockParser>())
		{
			Pipeline.BlockParsers.Insert(0, new ImageBlockParser());
		}

		if (!Pipeline.InlineParsers.Contains<ImageInlineParser>())
		{
			Pipeline.InlineParsers.Add(new ImageInlineParser());
		}
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);
		ArgumentNullException.ThrowIfNull(Renderer);

		if (Renderer is HtmlRenderer HtmlRenderer)
		{
			if (!HtmlRenderer.ObjectRenderers.Contains<ImageBlockRenderer>())
			{
				HtmlRenderer.ObjectRenderers.Insert(0, new ImageBlockRenderer(CaptionPipeline));
			}

			if (!HtmlRenderer.ObjectRenderers.Contains<ImageInlineRenderer>())
			{
				HtmlRenderer.ObjectRenderers.Add(new ImageInlineRenderer());
			}
		}
	}

	/// <summary>
	/// Returns every normalized file slug referenced by <c>{{Image ...}}</c> blocks (including multi-image rows) and inline images in the document.
	/// </summary>
	/// <param name="Document">The parsed markdown document.</param>
	/// <returns>Normalized lookup slugs in document order.</returns>
	public static IEnumerable<string> ReferencedFileSlugs(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);

		foreach (ImageBlock Block in Document.Descendants<ImageBlock>())
		{
			foreach (ImageItem Item in Block.Items)
			{
				if (!string.IsNullOrWhiteSpace(Item.UrlSlug))
				{
					yield return ArticleUrlHelper.NormalizeLookupSlug(Item.UrlSlug.Trim());
				}
			}
		}

		foreach (ImageInline Inline in Document.Descendants<ImageInline>())
		{
			if (!string.IsNullOrWhiteSpace(Inline.UrlSlug))
			{
				yield return ArticleUrlHelper.NormalizeLookupSlug(Inline.UrlSlug.Trim());
			}
		}
	}

	/// <summary>
	/// Asynchronously resolves all <c>{{Image ...}}</c> block items and inline references in the document to file URLs.
	/// </summary>
	/// <param name="Document">The markdown document.</param>
	/// <param name="Context">The database context.</param>
	/// <param name="SiteId">The current site ID.</param>
	/// <param name="Culture">The culture code.</param>
	/// <param name="CancellationToken">A cancellation token.</param>
	public static async Task EnrichAsync(
		MarkdownDocument Document,
		WikiWikiWorldDbContext Context,
		int SiteId,
		string Culture,
		CancellationToken CancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(Document);
		ArgumentNullException.ThrowIfNull(Context);

		List<ImageBlock> Blocks = [.. Document.Descendants<ImageBlock>()];
		List<IImageRenderItem> RenderItems =
		[
			.. Blocks.SelectMany(Block => Block.Items),
			.. Document.Descendants<ImageInline>()
		];

		if (RenderItems.Count == 0)
		{
			return;
		}

		foreach (ImageBlock Block in Blocks)
		{
			Block.SiteId = SiteId;
		}

		List<string> Slugs = [.. RenderItems
			.Select(Item => ArticleUrlHelper.NormalizeLookupSlug(Item.UrlSlug.Trim()))
			.Distinct(StringComparer.OrdinalIgnoreCase)];

		List<ArticleRevision> Articles = await Context.ArticleRevisions
			.AsNoTracking()
			.Where(x => x.SiteId == SiteId && x.Culture == Culture && Slugs.Contains(x.UrlSlug) && x.IsCurrent && x.DateDeleted == null)
			.ToListAsync(CancellationToken);

		Dictionary<string, ArticleRevision> ArticleLookup = Articles.ToDictionary(a => a.UrlSlug, StringComparer.OrdinalIgnoreCase);

		List<Guid> FileIds = [.. Articles
			.Where(a => a.CanonicalFileId.HasValue)
			.Select(a => a.CanonicalFileId!.Value)
			.Distinct()];

		List<FileRevision> Files = FileIds.Count > 0
			? await Context.FileRevisions
				.AsNoTracking()
				.Where(f => FileIds.Contains(f.CanonicalFileId) && f.IsCurrent == true && f.DateDeleted == null)
				.ToListAsync(CancellationToken)
			: [];

		Dictionary<Guid, FileRevision> FileLookup = Files.ToDictionary(f => f.CanonicalFileId);

		foreach (IImageRenderItem Item in RenderItems)
		{
			Item.SiteId = SiteId;
			string Slug = ArticleUrlHelper.NormalizeLookupSlug(Item.UrlSlug.Trim());
			if (ArticleLookup.TryGetValue(Slug, out ArticleRevision? Article))
			{
				Item.CachedArticle = Article;
				if (Article.CanonicalFileId.HasValue && FileLookup.TryGetValue(Article.CanonicalFileId.Value, out FileRevision? File))
				{
					Item.CachedFile = File;
				}
			}
		}
	}

	/// <summary>
	/// Lists save warnings for <c>{{Image ...}}</c> directives with unknown properties, invalid row layouts, or unsupported option values.
	/// </summary>
	/// <param name="Document">The parsed article document.</param>
	/// <returns>One plain-English warning per problem in document order; empty when valid.</returns>
	public static IReadOnlyList<string> FindProblems(MarkdownDocument Document)
	{
		ArgumentNullException.ThrowIfNull(Document);

		List<string> Problems = [];
		foreach (ImageBlock Block in Document.Descendants<ImageBlock>())
		{
			int LineNumber = Block.Line + 1;
			bool IsRow = Block.Items.Count > 1;

			foreach (string Stray in Block.StraySeparators)
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} contains \"{Stray}\". Use |~| between images and |#| between properties.");
			}

			if (Block.EmptyItemCount > 0)
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} has an empty item around |~|. Remove the extra |~| separator or supply a file slug.");
			}

			if (IsRow && Block.Items.Count > ImageDirectiveParser.MaxRecommendedRowItems)
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} has {Block.Items.Count} images in one row. Keep side-by-side rows to 2 or 3 images so they stay readable.");
			}

			if (Block.HasItemLevelContainerOption)
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} Layout, Size, and Frame apply to the whole row. Put them on the opening options line before the first |~|.");
			}

			ValidateCommonOptions(
				Problems,
				LineNumber,
				Block.Layout,
				Block.Size,
				Block.Frame,
				Block.Caption,
				Block.CaptionPosition,
				Block.Link,
				Block.UnknownProperties,
				IsRow);

			if (IsRow)
			{
				for (int i = 0; i < Block.Items.Count; i++)
				{
					ImageItem Item = Block.Items[i];
					int ItemNumber = i + 1;

					foreach (string Unknown in Item.UnknownProperties)
					{
						Problems.Add($"Line {LineNumber}: {{{{Image}}}} item {ItemNumber} has an unknown property \"{Unknown}\". "
							+ "Supported item properties are Alt, Caption, CaptionPosition, Credit, and Link.");
					}

					if (Item.CaptionPosition is not null)
					{
						if (!ImageDirectiveParser.IsValidCaptionPosition(Item.CaptionPosition))
						{
							Problems.Add($"Line {LineNumber}: {{{{Image}}}} item {ItemNumber} CaptionPosition=\"{Item.CaptionPosition}\" is not supported. "
								+ "Use bottom or top.");
						}
						else if (ImageDirectiveParser.ResolveCaptionPosition(Item.CaptionPosition) == "top" &&
							string.IsNullOrWhiteSpace(Item.Caption))
						{
							Problems.Add($"Line {LineNumber}: {{{{Image}}}} item {ItemNumber} CaptionPosition=\"{Item.CaptionPosition}\" has no effect without Caption.");
						}
					}

					if (Item.Link is not null && !ImageDirectiveParser.IsValidLink(Item.Link))
					{
						Problems.Add($"Line {LineNumber}: {{{{Image}}}} item {ItemNumber} Link=\"{Item.Link}\" is not supported. "
							+ "Use file or none.");
					}
				}
			}
		}

		foreach (ImageInline Inline in Document.Descendants<ImageInline>())
		{
			ValidateCommonOptions(
				Problems,
				Inline.Line + 1,
				Inline.Layout,
				Inline.Size,
				Inline.Frame,
				Inline.Caption,
				Inline.CaptionPosition,
				Inline.Link,
				Inline.UnknownProperties,
				IsRow: false);
		}

		return Problems;
	}

	/// <summary>Validates container-level or single-image options and appends plain-English warnings to <paramref name="Problems"/>.</summary>
	private static void ValidateCommonOptions(
		List<string> Problems,
		int LineNumber,
		string? Layout,
		string? Size,
		string? Frame,
		string? Caption,
		string? CaptionPosition,
		string? Link,
		IReadOnlyList<string> UnknownProperties,
		bool IsRow)
	{
		foreach (string Unknown in UnknownProperties)
		{
			Problems.Add($"Line {LineNumber}: {{{{Image}}}} has an unknown property \"{Unknown}\". "
				+ "Supported properties are Layout, Size, Frame, Alt, Caption, CaptionPosition, Credit, and Link.");
		}

		if (Layout is not null)
		{
			if (!ImageDirectiveParser.IsValidLayout(Layout))
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} Layout=\"{Layout}\" is not supported. "
					+ "Use center, aside, start, full, breakout, or max.");
			}
			else if (IsRow && ImageDirectiveParser.ResolveLayout(Layout) is "aside" or "start")
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} Layout=\"{Layout}\" is not supported for multi-image rows. "
					+ "Use center, full, breakout, or max.");
			}
		}

		if (Size is not null)
		{
			if (!ImageDirectiveParser.IsValidSize(Size))
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} Size=\"{Size}\" is not supported. "
					+ "Use small, medium, or large.");
			}
			else
			{
				string ResolvedLayout = IsRow
					? ImageDirectiveParser.ResolveRowLayout(Layout)
					: ImageDirectiveParser.ResolveLayout(Layout);
				if (ResolvedLayout is "full" or "breakout" or "max")
				{
					Problems.Add($"Line {LineNumber}: {{{{Image}}}} Size=\"{Size}\" has no effect with Layout={ResolvedLayout}. "
						+ "Size only applies to center, aside, and start layouts.");
				}
			}
		}

		if (Frame is not null && !ImageDirectiveParser.IsValidFrame(Frame))
		{
			Problems.Add($"Line {LineNumber}: {{{{Image}}}} Frame=\"{Frame}\" is not supported. "
				+ "Use none, border, paper, or dark.");
		}

		if (CaptionPosition is not null)
		{
			if (!ImageDirectiveParser.IsValidCaptionPosition(CaptionPosition))
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} CaptionPosition=\"{CaptionPosition}\" is not supported. "
					+ "Use bottom or top.");
			}
			else if (ImageDirectiveParser.ResolveCaptionPosition(CaptionPosition) == "top" &&
				string.IsNullOrWhiteSpace(Caption) && !IsRow)
			{
				Problems.Add($"Line {LineNumber}: {{{{Image}}}} CaptionPosition=\"{CaptionPosition}\" has no effect without Caption.");
			}
		}

		if (Link is not null && !ImageDirectiveParser.IsValidLink(Link))
		{
			Problems.Add($"Line {LineNumber}: {{{{Image}}}} Link=\"{Link}\" is not supported. "
				+ "Use file or none.");
		}
	}
}
