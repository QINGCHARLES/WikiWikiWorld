using Markdig;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Embeds the current MP4 revision of a File article through an on-demand HTML video player.</summary>
public sealed class VideoExtension : IMarkdownExtension
{
	/// <inheritdoc/>
	public void Setup(MarkdownPipelineBuilder Pipeline)
	{
		Pipeline.BlockParsers.InsertBefore<ParagraphBlockParser>(new VideoParser());
	}

	/// <inheritdoc/>
	public void Setup(MarkdownPipeline Pipeline, IMarkdownRenderer Renderer)
	{
		if (Renderer is HtmlRenderer Html && !Html.ObjectRenderers.Contains<VideoRenderer>())
		{
			Html.ObjectRenderers.Add(new VideoRenderer());
		}
	}

	/// <summary>Resolves referenced File articles and their active MP4 revisions in the article's site and culture.</summary>
	/// <param name="Document">The parsed article.</param>
	/// <param name="Context">The database context for the article.</param>
	/// <param name="SiteId">The site owning the articles and files.</param>
	/// <param name="Culture">The article's content culture.</param>
	/// <param name="CancellationToken">Cancels the lookup when rendering is abandoned.</param>
	/// <returns>A task completing after embed destinations are attached.</returns>
	public static async Task EnrichAsync(MarkdownDocument Document, WikiWikiWorldDbContext Context,
		int SiteId, string Culture, CancellationToken CancellationToken)
	{
		List<VideoBlock> Blocks = [.. Document.Descendants<VideoBlock>()];
		if (Blocks.Count == 0) return;

		string[] Slugs = [.. Blocks.Select(Block => Block.Slug).Distinct(StringComparer.OrdinalIgnoreCase)];
		var Videos = await Context.ArticleRevisions.AsNoTracking()
			.Where(Article => Article.SiteId == SiteId && Article.Culture == Culture && Article.Type == ArticleType.File
				&& Article.IsCurrent && Article.DateDeleted == null && Slugs.Contains(Article.UrlSlug))
			.Join(Context.FileRevisions.AsNoTracking().Where(File => File.IsCurrent == true && File.DateDeleted == null
				&& File.Type == FileType.Video && File.MimeType == VideoFileHelper.ContentType),
				Article => Article.CanonicalFileId, File => (Guid?)File.CanonicalFileId,
				(Article, File) => new { Article.UrlSlug, Article.Title, File.CanonicalFileId, File.Id, File.Filename })
			.ToDictionaryAsync(File => File.UrlSlug, StringComparer.OrdinalIgnoreCase, CancellationToken);

		foreach (VideoBlock Block in Blocks)
		{
			if (!Videos.TryGetValue(Block.Slug, out var Video) || !VideoFileHelper.IsMp4(Video.Filename)) continue;
			Block.Title = Video.Title;
			Block.VideoUrl = ImageUrlHelper.BuildImageUrl(SiteId, Video.CanonicalFileId, Video.Id, Video.Filename);
		}
	}

	/// <summary>Holds the authored fallback link and the video resolved for this render.</summary>
	/// <param name="Parser">The parser that recognized the directive.</param>
	/// <param name="Slug">The bare File article slug.</param>
	/// <param name="Caption">The optional plain-text figure caption.</param>
	private sealed class VideoBlock(BlockParser Parser, string Slug, string? Caption) : LeafBlock(Parser)
	{
		/// <summary>Gets the database slug of the requested File article.</summary>
		public string Slug { get; } = Slug;

		/// <summary>Gets the optional description shown below the player.</summary>
		public string? Caption { get; } = Caption;

		/// <summary>Gets or sets the resolved title for the play control's accessible name.</summary>
		public string? Title { get; set; }

		/// <summary>Gets or sets the revision URL to load after activation.</summary>
		public string? VideoUrl { get; set; }
	}

	/// <summary>Recognizes standalone Video directives while leaving incomplete or invalid syntax in the article text.</summary>
	private sealed class VideoParser : BlockParser
	{
		private const string Marker = "{{Video ";

		/// <summary>Registers the first character shared by Video directives.</summary>
		public VideoParser()
		{
			OpeningCharacters = ['{'];
		}

		/// <inheritdoc/>
		public override BlockState TryOpen(BlockProcessor Processor)
		{
			if (Processor.IsCodeIndent) return BlockState.None;
			StringSlice Line = Processor.Line;
			Line.Trim();
			if (!Line.Match(Marker)) return BlockState.None;

			int Start = Line.Start + Marker.Length;
			int Close = DirectiveSyntax.FindClosingDelimiter(Line.Text, Start);
			if (Close + 1 != Line.End || Close < Start) return BlockState.None;

			string[] Properties = [.. DirectiveSyntax.SplitProperties(Line.Text[Start..Close])];
			string Reference = Properties[0].Trim();
			if (!ArticleUrlHelper.HasFileNamespacePrefix(Reference)) return BlockState.None;
			string Slug = ArticleUrlHelper.NormalizeLookupSlug(Reference).Trim();
			if (Slug.Length == 0 || ArticleUrlHelper.ContainsUrlBreakingCharacter(Slug)) return BlockState.None;

			string? Caption = null;
			if (Properties.Length > 1)
			{
				string Property = Properties[1].Trim();
				int EqualsIndex = Property.IndexOf('=');
				if (Properties.Length > 2 || EqualsIndex < 0
					|| !Property.AsSpan(0, EqualsIndex).Trim().Equals("Caption", StringComparison.OrdinalIgnoreCase))
					return BlockState.None;
				Caption = Property[(EqualsIndex + 1)..].Trim();
			}

			Processor.NewBlocks.Push(new VideoBlock(this, Slug, Caption)
			{
				Column = Processor.Column,
				Span = new SourceSpan(Processor.Start, Processor.Line.End)
			});
			return BlockState.BreakDiscard;
		}
	}

	/// <summary>Renders a playable poster with a direct link that works before scripts run.</summary>
	private sealed class VideoRenderer : HtmlObjectRenderer<VideoBlock>
	{
		/// <inheritdoc/>
		protected override void Write(HtmlRenderer Renderer, VideoBlock Block)
		{
			string FileUrl = ArticleUrlHelper.BuildArticlePath(Block.Slug, ArticleType.File);
			if (Block.VideoUrl is not string VideoUrl)
			{
				Renderer.Write("<p><a href=\"").WriteEscape(FileUrl).Write("\">")
					.WriteEscape(SharedResource.Text("Video unavailable. Open the file article.")).WriteLine("</a></p>");
				return;
			}

			string Title = Block.Title ?? Block.Slug;
			Renderer.Write("<figure class=\"video-embed\"><a class=\"video-embed__play\" href=\"").WriteEscape(VideoUrl)
				.Write("\" aria-label=\"").WriteEscape(SharedResource.Format("Play {0}", Title)).Write("\">")
				.Write("<img width=\"640\" height=\"360\" loading=\"lazy\" decoding=\"async\" alt=\"\" src=\"")
				.WriteEscape(VideoUrl + VideoFileHelper.PosterSuffix)
				.Write("\"><span class=\"video-embed__icon\" aria-hidden=\"true\"></span></a>");
			Renderer.Write("<figcaption>");
			if (!string.IsNullOrWhiteSpace(Block.Caption))
			{
				Renderer.WriteEscape(Block.Caption).Write(" ");
			}
			Renderer.Write("<a href=\"").WriteEscape(FileUrl).Write("\">")
				.WriteEscape(SharedResource.Text("File details")).WriteLine("</a></figcaption></figure>");
		}
	}
}
