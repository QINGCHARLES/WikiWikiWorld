using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Syntax;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Recognizes the optional editorial phrase appended to the article's HTML title.</summary>
public sealed class TitleSuffixExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline) => Pipeline.BlockParsers.AddIfNotAlready<TitleSuffixParser>();

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		// This block carries metadata only and has no rendered content.
	}
}

/// <summary>Holds the plain text supplied by an editor for this revision's browser title.</summary>
/// <param name="Parser">The parser that recognized the directive.</param>
/// <param name="Text">The trimmed phrase between the directive name and closing braces.</param>
internal sealed class TitleSuffixBlock(BlockParser Parser, string Text) : LeafBlock(Parser)
{
	/// <summary>Gets the phrase for the HTML head. An empty value suppresses the suffix.</summary>
	public string Value { get; } = Text;
}

/// <summary>Reads one standalone title directive at document level, outside quoted or code examples.</summary>
internal sealed class TitleSuffixParser : BlockParser
{
	/// <summary>Limits parser dispatch to lines beginning with an opening brace.</summary>
	public TitleSuffixParser() => OpeningCharacters = ['{'];

	/// <inheritdoc/>
	public override BlockState TryOpen(BlockProcessor Processor)
	{
		const string Marker = "{{TitleSuffix";
		StringSlice Line = Processor.Line;
		if (Processor.IsCodeIndent || Processor.CurrentContainer is not MarkdownDocument || !Line.Match(Marker))
			return BlockState.None;

		string Tail = Line.ToString()[Marker.Length..];
		int End = Tail.IndexOf("}}", StringComparison.Ordinal);
		if (End < 0 || (End > 0 && !char.IsWhiteSpace(Tail[0])) || !string.IsNullOrWhiteSpace(Tail[(End + 2)..]))
			return BlockState.None;

		Processor.NewBlocks.Push(new TitleSuffixBlock(this, Tail[..End].Trim()));
		Processor.Line.Start = Line.End + 1;
		return BlockState.BreakDiscard;
	}
}
