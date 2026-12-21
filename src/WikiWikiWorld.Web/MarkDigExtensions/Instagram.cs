using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// A validated Instagram post: the kind of permalink it uses and its shortcode.
/// </summary>
/// <param name="Kind">The lowercase permalink kind: <c>reel</c> for a reel, otherwise <c>p</c>, which Instagram serves for every post.</param>
/// <param name="Code">The post's shortcode, made only of letters, digits, <c>-</c> and <c>_</c>.</param>
internal sealed record class InstagramPost(string Kind, string Code)
{
	/// <summary>Gets the path that identifies the post on instagram.com, such as <c>reel/ABC123</c>, without slashes around it.</summary>
	public string Path => $"{Kind}/{Code}";

	/// <summary>Gets the canonical public address of the post, with no tracking parameters.</summary>
	public string Url => $"https://www.instagram.com/{Kind}/{Code}/";
}

/// <summary>
/// Validates the Instagram post references and account names accepted by <c>{{Instagram}}</c> and <c>{{InstagramLink}}</c>.
/// </summary>
/// <remarks>
/// Only instagram.com addresses with an explicit allowlist of paths and query parameters are accepted, so a directive
/// can never point a frame or link anywhere else. Sharing and tracking parameters are accepted and then dropped.
/// </remarks>
internal static class InstagramReference
{
	/// <summary>Letters, digits, <c>-</c> and <c>_</c>: the alphabet of Instagram shortcodes.</summary>
	private static readonly SearchValues<char> ShortcodeCharacters =
		SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

	/// <summary>Letters, digits, <c>.</c> and <c>_</c>: the alphabet of Instagram usernames.</summary>
	private static readonly SearchValues<char> UsernameCharacters =
		SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._");

	/// <summary>Query parameters Instagram adds when a post is shared; they are accepted and dropped.</summary>
	private static readonly string[] SharingParameterNames =
		["igsh", "igshid", "img_index", "hl", "utm_source", "utm_medium", "utm_campaign", "utm_content", "utm_term"];

	/// <summary>
	/// Parses a bare shortcode or an instagram.com post address.
	/// </summary>
	/// <param name="Reference">The author-supplied shortcode or address. A bare shortcode is treated as a <c>/p/</c> post.</param>
	/// <param name="Post">The validated post when parsing succeeds.</param>
	/// <returns><see langword="true"/> for a shortcode, or an address on instagram.com, www.instagram.com or
	/// m.instagram.com whose path is <c>/p/</c>, <c>/reel/</c>, <c>/reels/</c> or <c>/tv/</c> followed by a shortcode,
	/// optionally after the account name; otherwise, <see langword="false"/>.</returns>
	internal static bool TryParsePost(string Reference, [NotNullWhen(true)] out InstagramPost? Post)
	{
		Post = null;
		string Candidate = Reference.Trim();
		if (IsValidShortcode(Candidate))
		{
			Post = new InstagramPost("p", Candidate);
			return true;
		}

		if (!Uri.TryCreate(Candidate, UriKind.Absolute, out Uri? Address) ||
			Address.Scheme is not ("http" or "https") ||
			!Address.IsDefaultPort ||
			Address.UserInfo.Length > 0 ||
			Address.Fragment.Length > 0 ||
			Address.IdnHost.ToLowerInvariant() is not ("instagram.com" or "www.instagram.com" or "m.instagram.com"))
		{
			return false;
		}

		Dictionary<string, StringValues> Query = QueryHelpers.ParseQuery(Address.Query);
		foreach (KeyValuePair<string, StringValues> Parameter in Query)
		{
			if (!SharingParameterNames.Contains(Parameter.Key, StringComparer.Ordinal) || Parameter.Value.Count != 1) return false;
		}

		// Instagram links posts both as /reel/CODE/ and, on profile grids, as /account/reel/CODE/.
		string[] Segments = Address.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (Segments.Length == 3 && IsValidUsername(Segments[0])) Segments = Segments[1..];
		if (Segments.Length != 2 || !IsValidShortcode(Segments[1])) return false;

		// Old IGTV posts keep /tv/ addresses, but Instagram's /tv/…/embed/ frame is empty; /p/ serves them.
		string? Kind = Segments[0].ToLowerInvariant() switch
		{
			"p" or "tv" => "p",
			"reel" or "reels" => "reel",
			_ => null
		};
		if (Kind is null) return false;

		Post = new InstagramPost(Kind, Segments[1]);
		return true;
	}

	/// <summary>
	/// Tells whether a value can be an Instagram shortcode.
	/// </summary>
	/// <param name="Value">The candidate shortcode.</param>
	/// <returns><see langword="true"/> for 5 to 64 letters, digits, hyphens or underscores. Public posts use 11; the
	/// bound leaves room for the longer codes Instagram gives some posts without accepting arbitrary text.</returns>
	internal static bool IsValidShortcode([NotNullWhen(true)] string? Value) =>
		Value is { Length: >= 5 and <= 64 } && Value.AsSpan().IndexOfAnyExcept(ShortcodeCharacters) < 0;

	/// <summary>
	/// Accepts an Instagram username with or without its leading <c>@</c>.
	/// </summary>
	/// <param name="Value">The author-supplied account name.</param>
	/// <param name="Username">The username without <c>@</c> when it is valid.</param>
	/// <returns><see langword="true"/> for 1 to 30 letters, digits, dots or underscores.</returns>
	internal static bool TryNormalizeUsername(string Value, [NotNullWhen(true)] out string? Username)
	{
		string Candidate = Value.Trim();
		if (Candidate.StartsWith('@')) Candidate = Candidate[1..];
		Username = IsValidUsername(Candidate) ? Candidate : null;
		return Username is not null;
	}

	/// <summary>
	/// Tells whether a value is an Instagram username without its <c>@</c>.
	/// </summary>
	/// <param name="Value">The candidate username.</param>
	/// <returns><see langword="true"/> for 1 to 30 letters, digits, dots or underscores.</returns>
	private static bool IsValidUsername(string Value) =>
		Value.Length is >= 1 and <= 30 && Value.AsSpan().IndexOfAnyExcept(UsernameCharacters) < 0;
}

/// <summary>
/// Represents a validated <c>{{Instagram ...}}</c> article block.
/// </summary>
/// <param name="Parser">The block parser that created the block.</param>
public sealed class InstagramBlock(BlockParser Parser) : LeafBlock(Parser)
{
	/// <summary>Gets the post's path on instagram.com, such as <c>reel/ABC123</c>.</summary>
	public required string PostPath { get; init; }

	/// <summary>Gets the canonical public address of the post, used as the link before the frame loads.</summary>
	public required string PostUrl { get; init; }

	/// <summary>Gets the accessible post title supplied by the author.</summary>
	public required string Title { get; init; }

	/// <summary>Gets the optional plain-text figure caption.</summary>
	public string? Caption { get; init; }
}

/// <summary>
/// Parses standalone <c>{{Instagram POST |#| Title=… |#| Caption=…}}</c> article blocks.
/// </summary>
/// <remarks>
/// An invalid directive is not recognised and stays in the article as text, like an invalid <c>{{YouTube}}</c>.
/// </remarks>
public sealed class InstagramBlockParser : BlockParser
{
	/// <summary>The directive's opening marker, including the space before the post reference.</summary>
	internal const string MarkerStart = "{{Instagram ";

	/// <summary>
	/// Initializes a new instance of the <see cref="InstagramBlockParser"/> class, triggered by <c>{</c>.
	/// </summary>
	public InstagramBlockParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		ArgumentNullException.ThrowIfNull(Processor);
		if (Processor.IsCodeIndent) return BlockState.None;

		StringSlice Line = Processor.Line;
		if (!TryParseDirective(Line.ToString().Trim(), out InstagramPost? Post, out string? Title, out string? Caption))
		{
			return BlockState.None;
		}

		Processor.NewBlocks.Push(new InstagramBlock(this)
		{
			Line = Processor.LineIndex,
			Column = Processor.Column,
			Span = new SourceSpan(Processor.Start, Processor.Line.End),
			PostPath = Post.Path,
			PostUrl = Post.Url,
			Title = Title,
			Caption = Caption
		});
		return BlockState.BreakDiscard;
	}

	/// <summary>
	/// Parses and validates a complete Instagram directive line.
	/// </summary>
	/// <param name="Source">The directive line without surrounding whitespace.</param>
	/// <param name="Post">The validated post when parsing succeeds.</param>
	/// <param name="Title">The required, non-blank title when parsing succeeds.</param>
	/// <param name="Caption">The optional caption, or <see langword="null"/> when absent or blank.</param>
	/// <returns><see langword="true"/> when the line is exactly one directive with a valid post, a <c>Title=</c>, and no
	/// properties other than <c>Title</c> and <c>Caption</c>, each written once; otherwise, <see langword="false"/>.</returns>
	internal static bool TryParseDirective(
		string Source,
		[NotNullWhen(true)] out InstagramPost? Post,
		[NotNullWhen(true)] out string? Title,
		out string? Caption)
	{
		Post = null;
		Title = null;
		Caption = null;
		if (!Source.StartsWith(MarkerStart, StringComparison.Ordinal)) return false;

		int PayloadStart = MarkerStart.Length;
		int Close = DirectiveSyntax.FindClosingDelimiter(Source, PayloadStart);
		if (Close < PayloadStart || Close + 2 != Source.Length) return false;

		string[] Properties = [.. DirectiveSyntax.SplitProperties(Source[PayloadStart..Close])];
		if (Properties.Length < 2) return false;

		HashSet<string> Seen = new(StringComparer.OrdinalIgnoreCase);
		foreach (string Property in Properties.AsSpan(1))
		{
			int EqualsPosition = Property.IndexOf('=');
			if (EqualsPosition <= 0) return false;

			string Name = Property[..EqualsPosition].Trim();
			string Value = Property[(EqualsPosition + 1)..].Trim();
			if (!Seen.Add(Name)) return false;

			if (Name.Equals("Title", StringComparison.OrdinalIgnoreCase))
			{
				if (Value.Length == 0) return false;
				Title = Value;
			}
			else if (Name.Equals("Caption", StringComparison.OrdinalIgnoreCase))
			{
				Caption = Value.Length == 0 ? null : Value;
			}
			else
			{
				return false;
			}
		}

		return Title is not null && InstagramReference.TryParsePost(Properties[0], out Post);
	}
}

/// <summary>
/// Renders a validated Instagram block as a local placeholder that loads Instagram's embed frame only when activated.
/// </summary>
/// <remarks>
/// Nothing is requested from Instagram until the reader clicks: <c>article-view.js</c> then swaps the placeholder for
/// the frame and sizes it from Instagram's own height messages. Without JavaScript the placeholder opens the post on
/// Instagram. Class names avoid the provider's name, because social-annoyance blocker lists hide such elements.
/// </remarks>
public sealed class InstagramBlockRenderer : HtmlObjectRenderer<InstagramBlock>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, InstagramBlock Block)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Block);

		string EncodedTitle = WebUtility.HtmlEncode(Block.Title);
		Renderer.Write("<figure class=\"post-embed\">");
		Renderer.Write("<a class=\"post-embed__open\" href=\"").Write(WebUtility.HtmlEncode(Block.PostUrl));
		Renderer.Write("\" target=\"_blank\" rel=\"nofollow noopener\" data-post-path=\"").Write(Block.PostPath);

		// The frame title is translated here because article-view.js builds the frame without server help.
		Renderer.Write("\" data-frame-title=\"").Write(WebUtility.HtmlEncode(SharedResource.Format("Instagram post: {0}", Block.Title)));
		Renderer.Write("\" aria-label=\"").Write(SharedResource.FormatHtml("View {0} from Instagram", EncodedTitle)).Write("\">");
		Renderer.Write("<span class=\"post-embed__icon\" aria-hidden=\"true\"></span>");
		Renderer.Write("<span class=\"post-embed__title\">").Write(EncodedTitle).Write("</span>");
		Renderer.Write("<span class=\"post-embed__provider\">Instagram</span></a>");

		if (Block.Caption is not null)
		{
			Renderer.Write("<figcaption>").Write(WebUtility.HtmlEncode(Block.Caption)).Write("</figcaption>");
		}

		Renderer.WriteLine("</figure>");
	}
}

/// <summary>
/// Adds controlled, click-to-load Instagram post embeds to the full article Markdown pipeline.
/// </summary>
public sealed class InstagramExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);
		if (!Pipeline.BlockParsers.Contains<InstagramBlockParser>())
			Pipeline.BlockParsers.Insert(0, new InstagramBlockParser());
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		ArgumentNullException.ThrowIfNull(Pipeline);
		ArgumentNullException.ThrowIfNull(Renderer);
		if (Renderer is HtmlRenderer Html && !Html.ObjectRenderers.Contains<InstagramBlockRenderer>())
			Html.ObjectRenderers.Add(new InstagramBlockRenderer());
	}
}
