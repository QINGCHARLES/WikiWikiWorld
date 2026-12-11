using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace WikiWikiWorld.Web.MarkdigExtensions;

internal sealed partial class IssueNavigationExtension
{
	/// <summary>Reports syntax, placement, and target problems after either editor or API saves an article.</summary>
	/// <param name="Text">The saved Markdown, if any.</param>
	/// <param name="Type">The source article's namespace.</param>
	/// <param name="UrlSlug">The source article's current slug, used to detect self-links.</param>
	/// <param name="Context">The database context for checking targets in the source edition.</param>
	/// <param name="Pipeline">The same Markdown pipeline used to render articles.</param>
	/// <param name="SiteId">The source site's identifier.</param>
	/// <param name="Culture">The source article's language edition.</param>
	/// <param name="CancellationToken">Cancels database work if the caller stops waiting.</param>
	/// <returns>Actionable save warnings, with an empty result when there is nothing to fix.</returns>
	internal static async Task<IReadOnlyList<string>> FindProblemsAsync(string? Text, ArticleType Type, string? UrlSlug,
		WikiWikiWorldDbContext Context, MarkdownPipeline Pipeline, int SiteId, string Culture, CancellationToken CancellationToken)
	{
		if (Text is null || !Text.Contains(IssueNavigationParser.Marker, StringComparison.Ordinal)) return [];

		MarkdownDocument Document = Markdown.Parse(Text, Pipeline);
		List<string> Problems = [];
		foreach (LiteralInline Literal in Document.Descendants<LiteralInline>())
		{
			ReadOnlySpan<char> Content = Literal.Content.AsSpan();
			int MarkerStart = Content.IndexOf(IssueNavigationParser.Marker, StringComparison.Ordinal);
			if (MarkerStart < 0) continue;
			int AfterMarker = MarkerStart + IssueNavigationParser.Marker.Length;
			if (AfterMarker < Content.Length && !char.IsWhiteSpace(Content[AfterMarker]) && Content[AfterMarker] != '}') continue;
			Problems.Add($"Line {Literal.Line + 1}: {{{{IssueNavigation}}}} needs its own line outside lists and quotes, closed with }}}}.");
		}

		IssueNavigationBlock[] Blocks = [.. Document.OfType<IssueNavigationBlock>()];
		foreach (IssueNavigationBlock Entry in Blocks)
		{
			foreach (string Problem in Entry.Problems.Distinct(StringComparer.Ordinal))
			{
				Problems.Add($"Line {Entry.Line + 1}: {{{{IssueNavigation}}}}. {Problem}");
			}
		}
		if (Blocks.FirstOrDefault() is not { } Block) return Problems;
		foreach (IssueNavigationBlock Duplicate in Blocks.Skip(1))
		{
			Problems.Add($"Line {Duplicate.Line + 1}: Keep only one {{{{IssueNavigation}}}} per issue article.");
		}
		string Prefix = $"Line {Block.Line + 1}: {{{{IssueNavigation}}}}";
		if (Type != ArticleType.Article || !IsIssue(Document))
		{
			Problems.Add($"{Prefix} is available on issue articles only.");
			return Problems;
		}

		FindPositionProblems(Document, Block, Prefix, Problems);
		Dictionary<string, CoverArticleLookup.Article> Articles = await FindArticlesAsync(Block, Context, SiteId, Culture, CancellationToken);
		Guid? PreviousId = Validate(Block.PreviousSlug, "Previous");
		Guid? NextId = Validate(Block.NextSlug, "Next");
		if (PreviousId.HasValue && PreviousId == NextId)
			Problems.Add($"{Prefix} references the same issue in Previous= and Next=. Keep the direction that matches the run.");
		return Problems;

		Guid? Validate(string? Slug, string Direction)
		{
			if (Slug is null) return null;
			if (!Articles.TryGetValue(Slug, out CoverArticleLookup.Article? Target))
				Problems.Add($"{Prefix} {Direction}={Slug} does not resolve to an active article in this site and language.");
			else if (string.Equals(Target.Slug, UrlSlug, StringComparison.OrdinalIgnoreCase))
				Problems.Add($"{Prefix} {Direction}={Slug} links back to this issue.");
			else if (ParseIssue(Target, Pipeline) is null)
				Problems.Add($"{Prefix} {Direction}={Slug} is not a usable issue article.");
			else return Target.Id;
			return null;
		}
	}

	/// <summary>Checks the end-of-article position while allowing stubs without a bibliography.</summary>
	/// <param name="Document">The parsed source article.</param>
	/// <param name="Block">The first navigation block, which is the one that renders.</param>
	/// <param name="Prefix">The line and directive name to show in the warnings.</param>
	/// <param name="Problems">The list that receives placement warnings.</param>
	private static void FindPositionProblems(MarkdownDocument Document, IssueNavigationBlock Block, string Prefix, List<string> Problems)
	{
		int Position = Document.IndexOf(Block);
		int CitationsIndex = Document.OfType<CitationsBlock>().FirstOrDefault() is { } Citations ? Document.IndexOf(Citations) : -1;
		if (CitationsIndex >= 0 ? Position + 1 != CitationsIndex
			: Document.Take(Position).Any(Item => Item is CategoriesBlock or FootnotesBlock)
				|| Document.Skip(Position + 1).Any(Item => !IsEndMatter(Item)))
		{
			Problems.Add($"{Prefix} belongs immediately before {{{{Citations}}}}, or at the end of the body before end matter when there is no bibliography.");
		}
		if (Position > 0 && Document[Position - 1] is HeadingBlock)
			Problems.Add($"{Prefix} supplies its own heading. Remove the Markdown heading directly above it if it introduces the issue links.");
	}

	/// <summary>Recognizes the footer blocks and paragraphs that only assign categories.</summary>
	/// <param name="Block">A top-level block following the navigation.</param>
	/// <returns>Whether the block can follow navigation in an issue without a bibliography.</returns>
	private static bool IsEndMatter(Block Block) =>
		Block is CategoriesBlock or FootnotesBlock or StubBlock or IssueNavigationBlock ||
		Block is ParagraphBlock { Inline: { } Items } && Items.Descendants<Inline>().All(Item =>
			Item is CategoryInline or LineBreakInline || Item is LiteralInline Text && Text.Content.AsSpan().Trim().IsEmpty);
}
