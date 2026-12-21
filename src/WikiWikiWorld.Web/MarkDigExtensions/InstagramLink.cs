using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>
/// A validated <c>{{InstagramLink ...}}</c> reference: the Instagram address it points to and the label readers see.
/// </summary>
/// <param name="Url">The canonical https://www.instagram.com address built from the validated post or account.</param>
/// <param name="Label">The plain-text link label supplied by the author.</param>
internal sealed record class InstagramLinkTarget(string Url, string Label);

/// <summary>
/// An inline link to an Instagram post or account, written as <c>{{InstagramLink ...}}</c>.
/// </summary>
public sealed class InstagramLinkInline : LeafInline
{
	/// <summary>Gets the canonical Instagram address the link points to.</summary>
	public required string Url { get; init; }

	/// <summary>Gets the plain-text label readers see.</summary>
	public required string Label { get; init; }
}

/// <summary>
/// Parses <c>{{InstagramLink Post=… |#| Label=…}}</c> and <c>{{InstagramLink Account=@… |#| Label=…}}</c>.
/// </summary>
/// <remarks>
/// It names an Instagram post or account in prose. Unlike the <c>{{Instagram}}</c> embed it always works, including
/// for posts Instagram shows only to signed-in or adult viewers. An invalid directive is left as literal text, and
/// <see cref="WikiWikiWorld.Web.Services.ArticleSaveWarnings"/> reports it when the article is saved.
/// </remarks>
public sealed class InstagramLinkParser : InlineParser
{
	/// <summary>The directive's opening marker, including the space before its first property.</summary>
	internal const string MarkerStart = "{{InstagramLink ";

	/// <summary>The properties a directive may set, matched without regard to case.</summary>
	private static readonly FrozenSet<string> PropertyNames =
		FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "Post", "Account", "Label");

	/// <summary>
	/// Initializes a new instance of the <see cref="InstagramLinkParser"/> class, triggered by <c>{</c>.
	/// </summary>
	public InstagramLinkParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override bool Match(InlineProcessor Processor, ref StringSlice Slice)
	{
		if (!Slice.Match(MarkerStart)) return false;

		int PayloadStart = Slice.Start + MarkerStart.Length;
		int EndPosition = DirectiveSyntax.FindClosingDelimiter(Slice.Text, PayloadStart);
		if (EndPosition < 0 || EndPosition + 1 > Slice.End) return false;

		if (!TryParsePayload(Slice.Text[PayloadStart..EndPosition], out InstagramLinkTarget? Target, out _)) return false;

		int InlineStart = Processor.GetSourcePosition(Slice.Start, out int Line, out int Column);
		Processor.Inline = new InstagramLinkInline
		{
			Span = new SourceSpan(InlineStart, InlineStart + (EndPosition + 1 - Slice.Start)),
			Line = Line,
			Column = Column,
			Url = Target.Url,
			Label = Target.Label,
		};

		Slice.Start = EndPosition + 2;
		return true;
	}

	/// <summary>
	/// Validates a directive payload (the text between the opening marker and the closing braces).
	/// </summary>
	/// <param name="Payload">The <c>|#|</c>-separated properties.</param>
	/// <param name="Target">The validated link when parsing succeeds.</param>
	/// <param name="Problem">Why the payload is invalid, in plain English, when parsing fails.</param>
	/// <returns><see langword="true"/> when exactly one of <c>Post</c> or <c>Account</c> is valid and <c>Label</c> is
	/// present; otherwise, <see langword="false"/>.</returns>
	internal static bool TryParsePayload(
		string Payload,
		[NotNullWhen(true)] out InstagramLinkTarget? Target,
		[NotNullWhen(false)] out string? Problem)
	{
		Target = null;
		Dictionary<string, string> Properties = new(StringComparer.OrdinalIgnoreCase);
		foreach (string Property in DirectiveSyntax.SplitProperties(Payload))
		{
			int EqualsPosition = Property.IndexOf('=');
			string Name = EqualsPosition > 0 ? Property[..EqualsPosition].Trim() : string.Empty;
			if (!PropertyNames.Contains(Name))
			{
				Problem = $"\"{Property.Trim()}\" is not an InstagramLink property; use Post= or Account=, and Label=.";
				return false;
			}
			if (!Properties.TryAdd(Name, Property[(EqualsPosition + 1)..].Trim()))
			{
				Problem = $"{Name}= is written more than once.";
				return false;
			}
		}

		if (!Properties.TryGetValue("Label", out string? Label) || Label.Length == 0)
		{
			Problem = "Label= is missing: give the name readers should see, such as what the post shows.";
			return false;
		}

		bool HasPost = Properties.TryGetValue("Post", out string? PostReference);
		bool HasAccount = Properties.TryGetValue("Account", out string? AccountName);
		if (HasPost == HasAccount)
		{
			Problem = "Give exactly one of Post= or Account=.";
			return false;
		}

		string? Url = null;
		if (HasPost)
		{
			if (InstagramReference.TryParsePost(PostReference!, out InstagramPost? Post)) Url = Post.Url;
		}
		else if (InstagramReference.TryNormalizeUsername(AccountName!, out string? Username))
		{
			Url = $"https://www.instagram.com/{Username}/";
		}

		if (Url is null)
		{
			Problem = "The Post= or Account= value is not valid: a post is an instagram.com address of a post, reel or "
				+ "video (or its shortcode), and an account is @ followed by up to 30 letters, digits, dots or underscores.";
			return false;
		}

		Target = new InstagramLinkTarget(Url, Label);
		Problem = null;
		return true;
	}
}

/// <summary>
/// Renders an <see cref="InstagramLinkInline"/> as an ordinary link marked as going to Instagram.
/// </summary>
/// <remarks>
/// The mark comes from CSS (<c>a.post-link</c>); a visually hidden "(Instagram)" tells screen-reader users where the
/// link goes. The class avoids the provider's name, which social-annoyance blocker lists hide on every site. Links are
/// always <c>nofollow</c>, like the <c>{{Instagram}}</c> embed's fallback link.
/// </remarks>
public sealed class InstagramLinkRenderer : HtmlObjectRenderer<InstagramLinkInline>
{
	/// <inheritdoc/>
	protected override void Write(HtmlRenderer Renderer, InstagramLinkInline Inline)
	{
		ArgumentNullException.ThrowIfNull(Renderer);
		ArgumentNullException.ThrowIfNull(Inline);

		Renderer.Write("<a class=\"post-link\" href=\"");
		Renderer.Write(WebUtility.HtmlEncode(Inline.Url));
		Renderer.Write("\" rel=\"nofollow noopener\">");
		Renderer.WriteEscape(Inline.Label);
		Renderer.Write("<span class=\"visually-hidden\"> (Instagram)</span></a>");
	}
}

/// <summary>
/// Adds the <c>{{InstagramLink ...}}</c> inline directive to a pipeline.
/// </summary>
public sealed class InstagramLinkExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		if (!Pipeline.InlineParsers.Contains<InstagramLinkParser>())
			Pipeline.InlineParsers.Add(new InstagramLinkParser());
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer Html && !Html.ObjectRenderers.Contains<InstagramLinkRenderer>())
			Html.ObjectRenderers.Add(new InstagramLinkRenderer());
	}
}
