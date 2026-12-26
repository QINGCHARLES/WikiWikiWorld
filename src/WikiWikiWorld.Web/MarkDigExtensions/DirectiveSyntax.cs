using System.Text.RegularExpressions;

namespace WikiWikiWorld.Web.MarkdigExtensions;

/// <summary>Reads directive boundaries without treating nested properties or inline code as outer syntax.</summary>
internal static partial class DirectiveSyntax
{
	/// <summary>
	/// Lists the separator-shaped tokens in a list directive's payload other than the item separator <c>|~|</c> and the
	/// property separator <c>|#|</c>, such as an invented <c>|@|</c>. The parsers treat such a token as ordinary text, so
	/// the items on either side of it merge into one.
	/// </summary>
	/// <param name="Raw">The text collected between the directive's opening marker and its closing braces.</param>
	/// <returns>Each distinct stray token in source order; empty when there are none.</returns>
	internal static IReadOnlyList<string> FindStraySeparators(string Raw) =>
		[.. StraySeparatorRegex().Matches(Raw).Select(m => m.Value).Distinct(StringComparer.Ordinal)];

	/// <summary>Matches a single punctuation character between two pipes, other than <c>#</c> and <c>~</c>.</summary>
	[GeneratedRegex(@"\|[^\w\s|#~{}]\|")]
	private static partial Regex StraySeparatorRegex();

	/// <summary>Finds the matching end after a directive's opening marker has been consumed.</summary>
	/// <param name="Text">The source containing the directive payload.</param>
	/// <param name="Start">The first character after its opening marker.</param>
	/// <returns>The matching closing-brace position, or -1 for incomplete input.</returns>
	internal static int FindClosingDelimiter(string Text, int Start)
	{
		int Depth = 0;
		return FindClosingDelimiter(Text, Start, ref Depth);
	}

	/// <summary>
	/// Finds the matching end of a directive that is read one line at a time, carrying the nesting depth of inner
	/// directives (such as <c>{{YouTubeLink …}}</c> inside a <c>{{Timeline}}</c>) from one line to the next.
	/// </summary>
	/// <param name="Text">One line of the directive's source.</param>
	/// <param name="Start">The first character on the line to inspect.</param>
	/// <param name="Depth">How many inner directives are open; updated for the next line.</param>
	/// <returns>The outer closing-brace position on this line, or -1 when the directive continues.</returns>
	internal static int FindClosingDelimiter(string Text, int Start, ref int Depth)
	{
		foreach ((int Position, string Token) in ReadTokens(Text, Start))
		{
			if (Token == "{{") Depth++;
			else if (Token == "}}")
			{
				if (Depth == 0) return Position;
				Depth--;
			}
		}
		return -1;
	}

	/// <summary>Splits outer properties, retaining nested separators and Markdown escapes in each value.</summary>
	/// <param name="Text">The payload without its enclosing directive delimiters.</param>
	/// <returns>Property strings in source order, including empty properties.</returns>
	internal static IEnumerable<string> SplitProperties(string Text)
	{
		int Depth = 0;
		int Start = 0;
		foreach ((int Position, string Token) in ReadTokens(Text, 0))
		{
			if (Token == "{{") Depth++;
			else if (Token == "}}") Depth--;
			else if (Depth == 0)
			{
				yield return Text[Start..Position];
				Start = Position + Token.Length;
			}
		}
		yield return Text[Start..];
	}

	/// <summary>Finds possible field assignments outside nested directives and inline code.</summary>
	/// <param name="Value">One property value after the outer separators were consumed.</param>
	/// <returns>Whitespace-delimited names followed by an equals sign.</returns>
	internal static IEnumerable<string> EmbeddedKeys(string Value)
	{
		int Depth = 0;
		foreach ((int Position, string Token) in ReadTokens(Value, 0, IncludeEquals: true))
		{
			if (Token == "{{") Depth++;
			else if (Token == "}}") Depth--;
			else if (Depth == 0 && Token == "=")
			{
				int End = Position;
				while (End > 0 && Value[End - 1] is ' ' or '\t') End--;
				int Start = End;
				while (Start > 0 && (char.IsAsciiLetterOrDigit(Value[Start - 1]) || Value[Start - 1] == '-')) Start--;
				if (Start > 0 && Start < End && char.IsWhiteSpace(Value[Start - 1]))
				{
					yield return Value[Start..End];
				}
			}
		}
	}

	/// <summary>Enumerates structural tokens outside escaped punctuation and matched Markdown code spans.</summary>
	/// <param name="Text">The complete source being scanned.</param>
	/// <param name="Start">The first source position to inspect.</param>
	/// <param name="IncludeEquals">Expose assignment markers only during field validation.</param>
	/// <returns>The positions and text of unescaped structural tokens outside code spans.</returns>
	private static IEnumerable<(int Position, string Token)> ReadTokens(string Text, int Start, bool IncludeEquals = false)
	{
		for (int i = Start; i < Text.Length; i++)
		{
			if (Text[i] == '\\')
			{
				i++;
				continue;
			}
			if (Text[i] == '`')
			{
				i = FindCodeSpanEnd(Text, i);
				continue;
			}
			string? Token = IncludeEquals && Text[i] == '=' ? "="
				: Text.AsSpan(i).StartsWith("{{", StringComparison.Ordinal) ? "{{"
				: Text.AsSpan(i).StartsWith("}}", StringComparison.Ordinal) ? "}}"
				: Text.AsSpan(i).StartsWith("|#|", StringComparison.Ordinal) ? "|#|" : null;
			if (Token is null) continue;
			yield return (i, Token);
			i += Token.Length - 1;
		}
	}

	/// <summary>Skips code between equal backtick runs; unmatched opening backticks remain literal.</summary>
	/// <param name="Text">The source containing an opening backtick run.</param>
	/// <param name="Start">The first backtick in that run.</param>
	/// <returns>The final closing backtick, or the end of an unmatched opening run.</returns>
	private static int FindCodeSpanEnd(string Text, int Start)
	{
		int OpeningEnd = Start;
		while (OpeningEnd < Text.Length && Text[OpeningEnd] == '`') OpeningEnd++;
		int OpeningLength = OpeningEnd - Start;
		for (int i = OpeningEnd; i < Text.Length; i++)
		{
			if (Text[i] != '`') continue;
			int ClosingStart = i;
			while (i < Text.Length && Text[i] == '`') i++;
			if (i - ClosingStart == OpeningLength) return i - 1;
			i--;
		}
		return OpeningEnd - 1;
	}
}
