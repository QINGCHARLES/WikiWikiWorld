using Markdig;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Enables an opt-in index of the current article's section links.</summary>
public sealed class ArticleContentsExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline) => Pipeline.BlockParsers.Add(new ContentsParser());

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer Html)
		{
			Html.ObjectRenderers.Add(new ContentsRenderer());
		}
	}

	/// <summary>Marks the author's chosen position without capturing any following prose.</summary>
	/// <param name="Parser">The parser that consumed the marker.</param>
	private sealed class ContentsBlock(BlockParser Parser) : LeafBlock(Parser);

	/// <summary>Recognizes only a standalone marker, leaving examples and malformed lines intact.</summary>
	private sealed class ContentsParser : BlockParser
	{
		/// <summary>Limits parser dispatch to lines starting with a brace.</summary>
		public ContentsParser() => OpeningCharacters = ['{'];

		/// <inheritdoc/>
		public override BlockState TryOpen(BlockProcessor Processor)
		{
			if (Processor.IsCodeIndent || !Processor.Line.ToString().TrimEnd().Equals("{{ArticleContents}}", StringComparison.Ordinal))
				return BlockState.None;

			Processor.NewBlocks.Push(new ContentsBlock(this));
			return BlockState.BreakDiscard;
		}
	}

	/// <summary>Collects rendered destinations after Markdig and reference enrichment have assigned IDs.</summary>
	private sealed class ContentsRenderer : HtmlObjectRenderer<ContentsBlock>
	{
		/// <summary>Groups a main link with its optional disclosure of subordinate links.</summary>
		/// <param name="Id">The existing heading target.</param>
		/// <param name="Title">Plain link text without inline markup.</param>
		private sealed record Section(string Id, string Title)
		{
			/// <summary>Third-level headings in reading order, excluding nested components.</summary>
			public List<Section> Subsections { get; } = [];
		}

		/// <inheritdoc/>
		protected override void Write(HtmlRenderer Renderer, ContentsBlock Block)
		{
			if (Block.Parent is not MarkdownDocument Document || Document.OfType<ContentsBlock>().First() != Block)
				return;

			List<Section> Sections = [];
			Section? Parent = null;
			foreach (Block Node in Document)
			{
				if (Node is HeadingBlock { Level: <= 2 } or FootnotesBlock or CitationsBlock)
				{
					Parent = null;
				}

				Section? Entry = Node switch
				{
					HeadingBlock { Level: 2 or 3 } Heading when Heading.TryGetAttributes()?.Id is { Length: > 0 } Id =>
						new(Id, HeadingAnchorExtension.ExtractPlainText(Heading.Inline)),
					FootnotesBlock { Count: > 0 } Notes => new(Notes.HeadingId, SharedResource.Text("Footnotes")),
					CitationsBlock { Citations.Count: > 0 } Sources => new(Sources.HeadingId, SharedResource.Text("Citations")),
					_ => null
				};
				if (Entry is null || Entry.Title.Length == 0)
				{
					continue;
				}

				if (Node is HeadingBlock { Level: 3 } && Parent is not null)
				{
					Parent.Subsections.Add(Entry);
				}
				else
				{
					Sections.Add(Entry);
					if (Node is HeadingBlock { Level: 2 })
					{
						Parent = Entry;
					}
				}
			}

			if (Sections.Count == 0) return;

			string Label = SharedResource.Text("In this article");
			Renderer.Write("<nav class=\"article-contents\" aria-label=\"");
			Renderer.WriteEscape(Label);
			Renderer.Write("\"><strong>");
			Renderer.WriteEscape(Label);
			Renderer.Write("</strong><ol>");
			foreach (Section Item in Sections)
			{
				Renderer.Write("<li>");
				WriteLink(Renderer, Item);
				if (Item.Subsections.Count > 0)
				{
					Renderer.Write("<details><summary>");
					Renderer.WriteEscape(SharedResource.Text("Subsections"));
					Renderer.Write($" ({Item.Subsections.Count})");
					Renderer.Write("<span class=\"visually-hidden\"> — ");
					Renderer.WriteEscape(Item.Title);
					Renderer.Write("</span></summary><ul>");
					foreach (Section Child in Item.Subsections)
					{
						Renderer.Write("<li>");
						WriteLink(Renderer, Child);
						Renderer.Write("</li>");
					}
					Renderer.Write("</ul></details>");
				}
				Renderer.Write("</li>");
			}
			Renderer.WriteLine("</ol></nav>");
		}

		/// <summary>Links to an existing target without reproducing links or citations inside its label.</summary>
		/// <param name="Renderer">The article HTML output.</param>
		/// <param name="Item">The destination and visible text.</param>
		private static void WriteLink(HtmlRenderer Renderer, Section Item)
		{
			Renderer.Write("<a href=\"#");
			Renderer.WriteEscape(HeadingAnchorExtension.Fragment(Item.Id));
			Renderer.Write("\">");
			Renderer.WriteEscape(Item.Title);
			Renderer.Write("</a>");
		}
	}
}
