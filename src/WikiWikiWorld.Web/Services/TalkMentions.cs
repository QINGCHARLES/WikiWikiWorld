using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Services;

/// <summary>Resolves public Talk handles in prose for both profile links and new-post delivery.</summary>
/// <param name="Context">Account directory shared with the current request.</param>
/// <param name="MarkdownFactory">Provides Talk's restricted Markdown dialect.</param>
/// <param name="Normalizer">Applies the same username normalization as Identity sign-in.</param>
public sealed partial class TalkMentions(WikiWikiWorldDbContext Context, IMarkdownPipelineFactory MarkdownFactory, ILookupNormalizer Normalizer)
{
	/// <summary>Bounds delivery per post without limiting how many profile links can be rendered.</summary>
	public const int RecipientLimit = 10;

	/// <summary>Matches whole Identity handles. An embedded @ belongs to an address, not a public mention.</summary>
	/// <returns>A bounded matcher for ordinary prose, including names with internal dots, pluses and dashes.</returns>
	[GeneratedRegex(@"(?<![\p{L}\p{M}\p{N}._+@/\\-])@([a-zA-Z0-9._+-]{1,256})(?![\p{L}\p{M}\p{N}._+@-])")]
	private static partial Regex Handle();

	/// <summary>Excludes link labels, images and quotations at any depth. Code and destinations are not literal nodes.</summary>
	/// <param name="Literal">An inline from a parsed discussion.</param>
	/// <returns>Whether the author is speaking directly in this piece of text.</returns>
	private static bool IsProse(LiteralInline Literal)
	{
		for (ContainerInline? Parent = Literal.Parent; Parent is not null; Parent = Parent.Parent)
		{
			if (Parent is LinkInline) return false;
			for (Block? Block = Parent.ParentBlock; Block is not null; Block = Block.Parent)
			{
				if (Block is QuoteBlock) return false;
			}
		}
		return true;
	}

	/// <summary>Enumerates matches in reading order, keeping offsets in the original Markdown text node.</summary>
	/// <param name="Document">Restricted Markdown tree shared by the preview and post renderers.</param>
	/// <returns>Literal, offset of the at sign and unnormalized name, excluding sentence-ending periods.</returns>
	private static IEnumerable<(LiteralInline Literal, int Start, string Name)> Find(MarkdownDocument Document)
	{
		foreach (LiteralInline Literal in Document.Descendants<LiteralInline>())
		{
			if (!IsProse(Literal)) continue;
			foreach (Match Match in Handle().Matches(Literal.Content.ToString()))
			{
				if (Match.Index == 0 && Literal.IsFirstCharacterEscaped) continue;
				string Name = Match.Groups[1].Value.TrimEnd('.');
				if (Name.Length > 0) yield return (Literal, Match.Index, Name);
			}
		}
	}

	/// <summary>Resolves all candidate handles together without loading private account fields.</summary>
	/// <param name="Names">Handles collected from one post or a whole thread.</param>
	/// <param name="CancellationToken">Cancels the directory lookup.</param>
	/// <returns>Identity-normalized names mapped to account IDs and canonical public spelling.</returns>
	private async Task<Dictionary<string, (Guid Id, string Name)>> ResolveAsync(IEnumerable<string> Names, CancellationToken CancellationToken)
	{
		string[] Keys = [.. Names.Select(n => Normalizer.NormalizeName(n)!).Distinct(StringComparer.Ordinal)];
		if (Keys.Length == 0) return [];
		return await Context.Users.Where(u => u.UserName != null && Keys.Contains(u.NormalizedUserName!))
			.Select(u => new { u.Id, u.UserName, u.NormalizedUserName })
			.ToDictionaryAsync(u => u.NormalizedUserName!, u => (u.Id, u.UserName!), CancellationToken);
	}

	/// <summary>Resolves distinct non-self recipients in the order the writer mentioned them.</summary>
	/// <param name="Post">New opening post or reply, before its first save.</param>
	/// <param name="CancellationToken">Cancels the account query.</param>
	/// <returns>Known accounts up to the per-post limit, without historical backfill.</returns>
	public async Task<IReadOnlyList<Guid>> RecipientsAsync(ArticleTalkSubjectPost Post, CancellationToken CancellationToken)
	{
		if (!Post.Text.Contains('@')) return [];
		MarkdownDocument Document = Markdown.Parse(Post.Text, MarkdownFactory.GetUserContentPipeline());
		string[] Names = [.. Find(Document).Select(m => m.Name).Distinct(StringComparer.OrdinalIgnoreCase)];
		Dictionary<string, (Guid Id, string Name)> Accounts = await ResolveAsync(Names, CancellationToken);
		List<Guid> Recipients = [];
		foreach (string Name in Names)
		{
			if (!Accounts.TryGetValue(Normalizer.NormalizeName(Name)!, out var Account) || Account.Id == Post.CreatedByUserId) continue;
			Recipients.Add(Account.Id);
			if (Recipients.Count == RecipientLimit) break;
		}
		return Recipients;
	}

	/// <summary>Renders profile links in an entire thread or one preview with a single batched account lookup.</summary>
	/// <param name="Texts">Untrusted Markdown bodies in display order.</param>
	/// <param name="CancellationToken">Cancels the directory query.</param>
	/// <returns>Restricted HTML in input order. Unrecognized names remain plain text.</returns>
	public async Task<IReadOnlyList<string>> RenderAsync(IEnumerable<string> Texts, CancellationToken CancellationToken)
	{
		MarkdownPipeline Pipeline = MarkdownFactory.GetUserContentPipeline();
		MarkdownDocument[] Documents = [.. Texts.Select(t => Markdown.Parse(t, Pipeline))];
		var Matches = Documents.SelectMany(Find).ToList();
		Dictionary<string, (Guid Id, string Name)> Accounts = await ResolveAsync(Matches.Select(m => m.Name), CancellationToken);
		foreach (var Group in Matches.GroupBy(m => m.Literal))
		{
			LiteralInline Literal = Group.Key;
			string Text = Literal.Content.ToString();
			int Offset = 0;
			foreach (var Match in Group)
			{
				if (!Accounts.TryGetValue(Normalizer.NormalizeName(Match.Name)!, out var Account)) continue;
				if (Match.Start > Offset) Literal.InsertBefore(new LiteralInline(Text[Offset..Match.Start]));
				LinkInline Link = new() { Url = $"/@{Uri.EscapeDataString(Account.Name)}/profile" };
				Link.AppendChild(new LiteralInline("@" + Match.Name));
				Literal.InsertBefore(Link);
				Offset = Match.Start + 1 + Match.Name.Length;
			}
			if (Offset == 0) continue;
			if (Offset < Text.Length) Literal.InsertBefore(new LiteralInline(Text[Offset..]));
			Literal.Remove();
		}
		return [.. Documents.Select(d => d.ToHtml(Pipeline))];
	}

	/// <summary>Returns a short prefix match for the signed-in composer, limited to public, mentionable usernames.</summary>
	/// <param name="Prefix">The fragment after the at sign, possibly empty.</param>
	/// <param name="AuthorId">Writer to omit from their own suggestions.</param>
	/// <param name="CancellationToken">Cancels superseded searches.</param>
	/// <returns>At most six public names with their original casing.</returns>
	public async Task<IReadOnlyList<string>> SuggestAsync(string Prefix, Guid AuthorId, CancellationToken CancellationToken)
	{
		if (Prefix.Length > 256 || Prefix.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-' or '+'))) return [];
		string Key = Normalizer.NormalizeName(Prefix)!;
		return await Context.Users.Where(u => u.Id != AuthorId && u.UserName != null && !u.UserName.Contains("@") && !u.UserName.EndsWith(".")
				&& u.NormalizedUserName != null && u.NormalizedUserName.StartsWith(Key))
			.OrderBy(u => u.NormalizedUserName).Select(u => u.UserName!).Take(6).ToListAsync(CancellationToken);
	}
}
