using System.Text.RegularExpressions;
using Markdig;

namespace WikiWikiWorld.Web.Services;

/// <summary>Controls how much comparison content may expand in the history list.</summary>
public enum DiffLayout
{
	/// <summary>One short passage fits under its timestamp.</summary>
	Inline,
	/// <summary>Several edits share a compact section list.</summary>
	Grouped,
	/// <summary>Long or distributed changes need the dedicated page.</summary>
	Full
}

/// <summary>One run of original text, always encoded by Razor.</summary>
/// <param name="Text">Text including its original spacing.</param>
/// <param name="Change">Negative for removal, positive for addition and zero for common text.</param>
public sealed record DiffRun(string Text, int Change);

/// <summary>A changed paragraph with its surrounding location in the article.</summary>
/// <param name="Section">The nearest section heading, empty for the introduction.</param>
/// <param name="Runs">Word-level edits in reading order.</param>
/// <param name="Gap">Unchanged paragraphs since the preceding edit.</param>
/// <param name="Previous">The preceding unchanged paragraph, if present.</param>
/// <param name="Next">The following unchanged paragraph, if present.</param>
/// <param name="Source">Whether the passage needs literal source formatting.</param>
public sealed record DiffPassage(string Section, IReadOnlyList<DiffRun> Runs, int Gap, string Previous, string Next, bool Source);

/// <summary>Compares two visible revisions, matching unchanged blocks before comparing words within each edit.</summary>
/// <param name="Passages">Only changed passages in document order.</param>
/// <param name="Added">Inserted words and punctuation tokens.</param>
/// <param name="Removed">Deleted words and punctuation tokens.</param>
/// <param name="Layout">The smallest presentation that fits this comparison.</param>
public sealed partial record RevisionDiff(IReadOnlyList<DiffPassage> Passages, int Added, int Removed, DiffLayout Layout)
{
	/// <summary>Separates paragraphs and adjacent Markdown headings without splitting soft line breaks.</summary>
	[GeneratedRegex(@"\n{2,}|(?<=\n)(?=#{1,6} )|(?<=^#{1,6} [^\n]*)\n", RegexOptions.Multiline)]
	private static partial Regex Boundaries();

	/// <summary>Finds words, individual CJK characters, whitespace and punctuation without dropping source text.</summary>
	[GeneratedRegex(@"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}]|[\p{L}\p{M}\p{N}＿_-[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}]]+|\s+|[\uD800-\uDBFF][\uDC00-\uDFFF]|.", RegexOptions.CultureInvariant)]
	private static partial Regex Tokens();

	/// <summary>Compares text and titles. Reading view ignores trailing whitespace but retains other markup-only edits.</summary>
	/// <param name="Before">The earlier article revision.</param>
	/// <param name="After">The later article revision.</param>
	/// <param name="Source">Keep Markdown markup and trailing whitespace for source inspection.</param>
	/// <returns>Changes with conservative limits on inline and grouped output.</returns>
	public static RevisionDiff Compare(ArticleRevision Before, ArticleRevision After, bool Source = false)
	{
		List<DiffPassage> Passages = [];
		int Added = 0, Removed = 0, Length = 0;
		bool Large = false;
		int Budget = 500_000;
		if (Before.Title != After.Title)
			Add(SharedResource.Text("Title"), Before.Title, After.Title, 0, "", "", true);
		if (Before.DisplayTitle != After.DisplayTitle)
			Add(SharedResource.Text("Display Title"), Before.DisplayTitle ?? "", After.DisplayTitle ?? "", 0, "", "", true);

		if (Before.Text != After.Text)
		{
			string[] Old = SplitPassages(Before.Text, Source);
			string[] New = SplitPassages(After.Text, Source);
			string Section = "";
			int Last = 0;
			foreach (var (Start, End, From, To) in Ranges(Old, New, ref Budget))
			{
				int Gap = 0;
				for (int i = Last; i < From; i++)
				{
					Section = Heading(New[i], Section);
					if (!New[i].StartsWith('#') && New[i].Length > 0) Gap++;
				}
				for (int i = 0; i < Math.Max(End - Start, To - From); i++)
				{
					string Left = Start + i < End ? Old[Start + i] : "";
					string Right = From + i < To ? New[From + i] : "";
					Section = Heading(Right.Length > 0 ? Right : Left, Section);
					Add(Section, Left, Right, i == 0 ? Gap : 0,
						i == 0 && From > Last && !New[From - 1].StartsWith('#') ? New[From - 1] : "",
						To < New.Length && !New[To].StartsWith('#') && i + 1 == Math.Max(End - Start, To - From) ? New[To] : "", Source);
				}
				Last = To;
			}
			if (Old.SequenceEqual(New))
				Add("", Before.Text, After.Text, 0, "", "", true);
		}

		DiffLayout Layout = Large || Passages.Count > 5 || Added + Removed > 180 || Length > 1800
			? DiffLayout.Full
			: Passages.Count <= 1 && Added + Removed <= 30 && Length <= 340 ? DiffLayout.Inline : DiffLayout.Grouped;
		return new(Passages, Added, Removed, Layout);

		// Count edits in the chosen representation, retaining source for markup-only differences.
		void Add(string HeadingText, string Left, string Right, int Gap, string Previous, string Next, bool Literal)
		{
			if (Left == Right) return;
			if (!Source && Left.AsSpan().TrimEnd().SequenceEqual(Right.AsSpan().TrimEnd())) return;
			Length += Math.Max(Left.Length, Right.Length);
			Large |= Left.Length + Right.Length > 2400 || Left.Contains("{{CoverGrid", StringComparison.OrdinalIgnoreCase)
				|| Right.Contains("{{CoverGrid", StringComparison.OrdinalIgnoreCase);
			bool Raw = Literal || Left.Contains("{{", StringComparison.Ordinal) || Right.Contains("{{", StringComparison.Ordinal)
				|| Left.Length + Right.Length > 16000;
			string A = Raw ? Left : Markdown.ToPlainText(Left).Trim();
			string B = Raw ? Right : Markdown.ToPlainText(Right).Trim();
			if (A == B)
			{
				Raw = true;
				A = Left;
				B = Right;
			}
			string[] X = Tokens().Matches(A).Select(m => m.Value).ToArray();
			string[] Y = Tokens().Matches(B).Select(m => m.Value).ToArray();
			List<DiffRun> Runs = [];
			int Cursor = 0;
			List<(int Start, int End, int From, int To)> Edits = Ranges(X, Y, ref Budget);
			for (int Index = 0; Index < Edits.Count; Index++)
			{
				var (Start, End, From, To) = Edits[Index];
				// A shared space between two replacements belongs to the phrase on each side.
				while (Index + 1 < Edits.Count && Edits[Index + 1].Start == End + 1 && string.IsNullOrWhiteSpace(X[End]))
				{
					Index++;
					End = Edits[Index].End;
					To = Edits[Index].To;
				}
				if (Start > Cursor) Runs.Add(new(string.Concat(X[Cursor..Start]), 0));
				if (End > Start) Runs.Add(new(string.Concat(X[Start..End]), -1));
				if (To > From) Runs.Add(new(string.Concat(Y[From..To]), 1));
				for (int i = Start; i < End; i++) if (!string.IsNullOrWhiteSpace(X[i])) Removed++;
				for (int i = From; i < To; i++) if (!string.IsNullOrWhiteSpace(Y[i])) Added++;
				Cursor = End;
			}
			if (Cursor < X.Length) Runs.Add(new(string.Concat(X[Cursor..]), 0));
			Passages.Add(new(HeadingText, Runs, Gap, Previous, Next, Raw));
		}
	}

	/// <summary>Keep final blank lines with the last passage so splitting cannot discard them from source comparisons.</summary>
	/// <param name="Text">Stored Markdown for one revision.</param>
	/// <param name="Source">Restore the exact suffix after locating the last passage.</param>
	/// <returns>Paragraphs and headings ready for alignment.</returns>
	private static string[] SplitPassages(string Text, bool Source)
	{
		string Body = Text.TrimEnd();
		string[] Blocks = Boundaries().Split(Body);
		if (Source && Body.Length < Text.Length)
		{
			Blocks[^1] += Text[Body.Length..];
		}
		return Blocks;
	}

	/// <summary>Tracks section names without treating ordinary text as a heading.</summary>
	/// <param name="Block">A source paragraph.</param>
	/// <param name="Current">The previous section name.</param>
	/// <returns>The new section or the previous one.</returns>
	private static string Heading(string Block, string Current) =>
		Block.StartsWith('#') && Block.TrimStart('#').StartsWith(' ') ? Block.TrimStart('#').Trim() : Current;

	/// <summary>Finds gaps in a longest common subsequence. Oversized middles remain a single replacement.</summary>
	/// <param name="X">Earlier sequence.</param>
	/// <param name="Y">Later sequence.</param>
	/// <param name="Budget">Remaining matrix cells shared by all passes for the pair.</param>
	/// <returns>Half-open replacement ranges, excluding identical prefixes and suffixes.</returns>
	private static List<(int Start, int End, int From, int To)> Ranges(string[] X, string[] Y, ref int Budget)
	{
		int Prefix = 0, M = X.Length, N = Y.Length;
		while (Prefix < M && Prefix < N && X[Prefix] == Y[Prefix]) Prefix++;
		while (M > Prefix && N > Prefix && X[M - 1] == Y[N - 1]) { M--; N--; }
		if (M == Prefix && N == Prefix) return [];
		long Cells = (long)(M - Prefix + 1) * (N - Prefix + 1);
		if (M == Prefix || N == Prefix || Cells > Budget) return [(Prefix, M, Prefix, N)];
		Budget -= (int)Cells;
		int[,] Lengths = new int[M - Prefix + 1, N - Prefix + 1];
		for (int i = M - 1; i >= Prefix; i--)
		{
			for (int j = N - 1; j >= Prefix; j--)
			{
				int a = i - Prefix, b = j - Prefix;
				Lengths[a, b] = X[i] == Y[j] ? Lengths[a + 1, b + 1] + 1 : Math.Max(Lengths[a + 1, b], Lengths[a, b + 1]);
			}
		}
		List<(int, int, int, int)> Result = [];
		int Left = Prefix, Right = Prefix;
		while (Left < M || Right < N)
		{
			int Start = Left, From = Right;
			while (Left < M && Right < N && X[Left] != Y[Right])
			{
				if (Lengths[Left - Prefix + 1, Right - Prefix] >= Lengths[Left - Prefix, Right - Prefix + 1]) Left++;
				else Right++;
			}
			if (Left == M) Right = N;
			if (Right == N) Left = M;
			if (Start != Left || From != Right) Result.Add((Start, Left, From, Right));
			Left++;
			Right++;
		}
		return Result;
	}
}
