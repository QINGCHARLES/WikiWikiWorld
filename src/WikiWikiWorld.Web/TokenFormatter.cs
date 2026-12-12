using System.Buffers;
using System.Collections.Frozen;
using System.Text;
using AngleSharp.Html;
using AngleSharp.Html.Parser;
using AngleSharp.Html.Parser.Tokens.Struct;
using AngleSharp.Text;
using static WikiWikiWorld.Web.HtmlFormattingRules;

namespace WikiWikiWorld.Web;

/// <summary>Writes balanced Razor documents directly to UTF-8. Defers tree repair and unfamiliar parsing contexts to AngleSharp's DOM builder.</summary>
internal static class TokenFormatter
{
	private static readonly FrozenSet<string> Void = new[]
	{
		"area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "param", "source",
		"track", "wbr"
	}.ToFrozenSet(StringComparer.Ordinal);

	private static readonly FrozenSet<string> SvgElements = new[]
	{
		"svg", "path", "circle", "rect", "line", "polyline", "polygon", "text", "g", "defs", "symbol", "use"
	}.ToFrozenSet(StringComparer.Ordinal);

	private static readonly FrozenSet<string> ClosesParagraph = new[]
	{
		"address", "article", "aside", "blockquote", "details", "dialog", "div", "dl", "fieldset",
		"figcaption", "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hgroup",
		"hr", "main", "menu", "nav", "ol", "p", "pre", "section", "table", "ul"
	}.ToFrozenSet(StringComparer.Ordinal);

	private static readonly SearchValues<char> Escapes = SearchValues.Create("&<>\u00a0\"");

	/// <summary>Stores output offsets so an empty element can be discarded without buffering its subtree.</summary>
	private struct Frame
	{
		public string Name;
		public int Start;
		public int Body;
		public bool Preserve;
		public bool BlockChild;
		public bool Svg;
		public bool EndsInText;
		public bool AfterComment;
	}

	/// <summary>Publishes a buffer only after the entire document has been tokenized successfully.</summary>
	/// <param name="Html">Raw Razor output.</param>
	/// <param name="CancellationToken">Cancels work between tokens.</param>
	/// <param name="Result">The completed document on success, otherwise empty.</param>
	/// <returns>False when DOM parsing is required, including HTML tokenizer errors.</returns>
	public static bool TryFormat(string Html, CancellationToken CancellationToken, out ReadOnlyMemory<byte> Result)
	{
		Result = default;
		if (!Html.AsSpan().TrimStart().StartsWith("<!doctype html>", StringComparison.OrdinalIgnoreCase))
			return false;

		using TextSource Source = new(Html);
		using HtmlTokenizer Lexer = new(Source, HtmlEntityProvider.ResolverExtended)
		{
			IsStrictMode = true
		};
		try
		{
			Result = Serialize(Html.Length, Lexer, CancellationToken);
			return !Result.IsEmpty;
		}
		catch (HtmlParseException)
		{
			return false;
		}
	}

	/// <summary>Tracks open element boundaries and discards the private buffer on unsupported markup.</summary>
	/// <param name="LengthChars">Source length for the initial output buffer estimate.</param>
	/// <param name="Lexer">AngleSharp tokenizer in strict mode.</param>
	/// <param name="CancellationToken">Request cancellation signal.</param>
	/// <returns>UTF-8 output or empty memory when the DOM builder must handle the document.</returns>
	private static ReadOnlyMemory<byte> Serialize(int LengthChars, HtmlTokenizer Lexer, CancellationToken CancellationToken)
	{
		ArrayBufferWriter<byte> Output = new(LengthChars + LengthChars / 4);
		Stack<Frame> Parents = new();
		Frame Current = new() { Name = "" };
		int Depth = 0;
		string? PendingText = null;
		bool SeenHtml = false, SeenHead = false, SeenBody = false;
		while (true)
		{
			CancellationToken.ThrowIfCancellationRequested();
			var Token = Lexer.GetStructToken();
			ReadOnlySpan<char> Data = Token.Data;
			string Name = Token.Type == HtmlTokenType.StartTag ? Data.ToString() : string.Empty;
			if (PendingText is not null)
			{
				// A following inline element keeps the preceding space, even in a mixed block.
				if (Token.Type is HtmlTokenType.Comment or HtmlTokenType.Character)
					return default;
				WriteText(Output, ref Current, PendingText, Name, Depth);
				PendingText = null;
			}
			switch (Token.Type)
			{
				case HtmlTokenType.EndOfFile:
					return Parents.Count == 0 && SeenBody ? Output.WrittenMemory : default;
				case HtmlTokenType.Doctype:
					if (Output.WrittenCount != 0)
						return default;
					Output.Write("<!DOCTYPE html>"u8);
					break;
				case HtmlTokenType.Comment:
					if (Current.Name == "" || Current.Svg || Current.Preserve || Current.EndsInText)
						return default;
					Indent(Output, Depth);
					Current.BlockChild = true;
					Current.AfterComment = true;
					Output.Write("<!--"u8);
					Encoding.UTF8.GetBytes(Data, Output);
					Output.Write("-->"u8);
					break;
				case HtmlTokenType.Character:
					if (Current.Name is "" or "html" or "head" or "table" or "thead" or "tbody" or "tfoot" or "tr" && !Data.IsWhiteSpace())
						return default;
					if (Current.Name is "pre" or "textarea" && Current.Body == Output.WrittenCount && Data.StartsWith("\n"))
					{
						Data = Data[1..];
					}
					if (Current.Name is "script" or "style")
					{
						Encoding.UTF8.GetBytes(Data.Trim(), Output);
					}
					else if (Current.Preserve)
					{
						Escape(Output, Data, false);
					}
					else if (!(Data.IsWhiteSpace() && (Current.Name == "" || Layout.Contains(Current.Name))))
					{
						if (Current.AfterComment)
							return default;
						PendingText = Data.ToString();
					}
					break;
				case HtmlTokenType.StartTag:
					Current.AfterComment = false;
					// Only explicit document boundaries are eligible. The DOM parser inserts omitted elements.
					if (Name == "html")
					{
						if (SeenHtml || Current.Name != "")
							return default;
						SeenHtml = true;
					}
					else if (Name == "head")
					{
						if (SeenHead || Current.Name != "html")
							return default;
						SeenHead = true;
					}
					else if (Name == "body")
					{
						if (!SeenHead || SeenBody || Current.Name != "html")
							return default;
						SeenBody = true;
					}
					else if (Current.Name is "" or "html" || RequiresTreeBuilder(Current, Name, Token.IsSelfClosing))
						return default;

					bool IsInline = Inline.Contains(Name);
					Frame Child = new()
					{
						Name = Name, Start = Output.WrittenCount, Svg = Current.Svg || Name == "svg",
						Preserve = Name is "pre" or "textarea" or "code" or "script" or "style"
					};
					if (!IsInline && !Current.EndsInText)
					{
						Indent(Output, Depth);
					}
					Current.EndsInText = false;
					if (!WriteStartTag(Output, Child, Token.Attributes))
						return default;
					if (Void.Contains(Name))
					{
						Current.BlockChild |= !IsInline;
						break;
					}
					if (Token.IsSelfClosing && Child.Svg)
					{
						Close(Output, Name);
						Current.BlockChild |= !IsInline;
						break;
					}
					Child.Body = Output.WrittenCount;
					Parents.Push(Current);
					Current = Child;
					if (!IsInline)
					{
						Depth++;
					}
					Lexer.State = Name switch
					{
						"script" => HtmlParseMode.Script,
						"style" => HtmlParseMode.Rawtext,
						"title" or "textarea" => HtmlParseMode.RCData,
						_ => HtmlParseMode.PCData
					};
					break;
				case HtmlTokenType.EndTag:
					if (!Data.SequenceEqual(Current.Name) || Parents.Count == 0)
					{
						return default;
					}
					bool Block = !Inline.Contains(Current.Name);
					if (Block)
					{
						Depth--;
					}
					if (Current.Body == Output.WrittenCount && Removable.Contains(Current.Name))
					{
						Rewind(Output, Current.Start);
						Current = Parents.Pop();
						break;
					}
					if (Block && Current.BlockChild && !Current.EndsInText && !Current.Preserve)
					{
						Indent(Output, Depth);
					}
					Close(Output, Current.Name);
					Current = Parents.Pop();
					Current.BlockChild |= Block;
					break;
			}
		}
	}

	/// <summary>Writes normalized attributes, retaining SVG casing and deferring special whitespace contexts.</summary>
	/// <param name="Output">Private document buffer.</param>
	/// <param name="Child">Opening element and its namespace context.</param>
	/// <param name="Attributes">Decoded attributes owned by the current token.</param>
	/// <returns>False when the element requires DOM processing.</returns>
	private static bool WriteStartTag(ArrayBufferWriter<byte> Output, Frame Child, StructAttributes Attributes)
	{
		Output.Write("<"u8);
		Encoding.UTF8.GetBytes(Child.Name, Output);
		for (int i = 0; i < Attributes.Count; i++)
		{
			var Attribute = Attributes[i];
			ReadOnlySpan<char> Key = Attribute.Name;
			if (Child.Svg && !Key.StartsWith("data-", StringComparison.Ordinal) && !Key.StartsWith("aria-", StringComparison.Ordinal))
			{
				// Only the site's icon vocabulary is safe without the DOM builder's foreign attribute adjustment.
				Key = Key switch
				{
					"viewbox" => "viewBox",
					"pathlength" => "pathLength",
					"xmlns" or "id" or "class" or "version" or "focusable" or "height" or "width" or
					"x" or "y" or "cx" or "cy" or "x1" or "x2" or "y1" or "y2" or "r" or "d" or "points" or
					"fill" or "stroke" or "stroke-width" or "stroke-linecap" or "stroke-linejoin" or "href" => Key,
					_ => default
				};
				if (Key.IsEmpty)
					return false;
			}
			ReadOnlySpan<char> Value = Attribute.Value;
			if (Value.IsEmpty && Key.StartsWith("data-", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (Key.Equals("contenteditable", StringComparison.OrdinalIgnoreCase) ||
				Key.Equals("style", StringComparison.OrdinalIgnoreCase) && Value.Contains("white-space", StringComparison.OrdinalIgnoreCase))
				return false;
			Output.Write(" "u8);
			Encoding.UTF8.GetBytes(Key, Output);
			Output.Write("=\""u8);
			Escape(Output, Value, true);
			Output.Write("\""u8);
		}
		Output.Write(">"u8);
		return true;
	}

	/// <summary>Leaves implied elements, special parsing modes and foreign content outside the site's SVG icons to the DOM parser.</summary>
	/// <param name="Parent">Currently open element.</param>
	/// <param name="Name">Incoming start tag.</param>
	/// <param name="SelfClosing">Whether the token contains an explicit closing slash.</param>
	/// <returns>True for contexts where the token stream cannot stand in for the DOM.</returns>
	private static bool RequiresTreeBuilder(Frame Parent, string Name, bool SelfClosing)
	{
		if (Parent.Preserve)
			return true;
		if (Parent.Svg)
			return !SvgElements.Contains(Name);
		if (SelfClosing && Name != "svg" && !Void.Contains(Name))
			return true;
		if (Name is "math" or "template" or "noscript" or "iframe" or "noembed" or "noframes" or "xmp" or "plaintext" or "listing" or "frameset")
			return true;
		return Parent.Name switch
		{
			"head" => Name is not ("meta" or "link" or "title" or "script" or "style" or "base"),
			"p" => ClosesParagraph.Contains(Name),
			"table" => Name is not ("caption" or "thead" or "tbody" or "tfoot" or "colgroup"),
			"thead" or "tbody" or "tfoot" => Name != "tr",
			"tr" => Name is not ("td" or "th"),
			"select" => Name is not ("optgroup" or "option"),
			"option" => true,
			"li" or "form" or "button" or "a" => Name == Parent.Name,
			_ => false
		};
	}

	/// <summary>Applies paragraph edge trimming and the pretty formatter's mixed-block whitespace rules with one token of lookahead.</summary>
	/// <param name="Output">Document buffer being assembled.</param>
	/// <param name="Current">Parent whose closing indentation depends on trailing text.</param>
	/// <param name="Text">Decoded text outside preserved elements.</param>
	/// <param name="NextName">Following start tag, or empty at the end of the parent.</param>
	/// <param name="Depth">Current indentation level.</param>
	private static void WriteText(ArrayBufferWriter<byte> Output, ref Frame Current, ReadOnlySpan<char> Text, string NextName, int Depth)
	{
		if (Content.Contains(Current.Name))
		{
			if (Current.Body == Output.WrittenCount)
			{
				Text = Text.TrimStart();
			}
			if (NextName.Length == 0)
			{
				Text = Text.TrimEnd();
			}
		}

		bool Mixed = !Inline.Contains(Current.Name) && !Inline.Contains(NextName) && (NextName.Length != 0 || Current.BlockChild);
		Current.EndsInText = Mixed && !Text.IsEmpty && !char.IsWhiteSpace(Text[^1]);
		if (Mixed)
		{
			bool LeadingSpace = !Text.IsEmpty && char.IsWhiteSpace(Text[0]);
			Text = Text.Trim();
			if (LeadingSpace && !Text.IsEmpty)
			{
				Indent(Output, Depth);
			}
		}
		Normalize(Output, Text);
	}

	/// <summary>Retains the previously encoded prefix when trimming or dropping empty content.</summary>
	/// <param name="Output">Document buffer being assembled.</param>
	/// <param name="LengthBytes">Number of bytes to retain.</param>
	private static void Rewind(ArrayBufferWriter<byte> Output, int LengthBytes)
	{
		Output.ResetWrittenCount();
		Output.Advance(LengthBytes);
	}

	/// <summary>Emits a block boundary at the current non-inline nesting depth.</summary>
	/// <param name="Output">Document buffer being assembled.</param>
	/// <param name="Depth">Number of tabs to emit.</param>
	private static void Indent(ArrayBufferWriter<byte> Output, int Depth)
	{
		Output.Write("\n"u8);
		Output.GetSpan(Depth)[..Depth].Fill((byte)'\t');
		Output.Advance(Depth);
	}

	/// <summary>Expands self-closing SVG elements and closes ordinary elements.</summary>
	/// <param name="Output">Document buffer being assembled.</param>
	/// <param name="Name">Tag name from the opening token.</param>
	private static void Close(ArrayBufferWriter<byte> Output, string Name)
	{
		Output.Write("</"u8);
		Encoding.UTF8.GetBytes(Name, Output);
		Output.Write(">"u8);
	}

	/// <summary>Collapses Unicode whitespace runs while retaining ordinary single spaces in their original spans.</summary>
	/// <param name="Output">Document buffer being assembled.</param>
	/// <param name="Text">Decoded text outside preserved content.</param>
	private static void Normalize(ArrayBufferWriter<byte> Output, ReadOnlySpan<char> Text)
	{
		int Start = 0;
		for (int i = 0; i < Text.Length; i++)
		{
			if (!char.IsWhiteSpace(Text[i]) || (Text[i] == ' ' && (i + 1 == Text.Length || !char.IsWhiteSpace(Text[i + 1]))))
			{
				continue;
			}
			Escape(Output, Text[Start..i], false);
			Output.Write(" "u8);
			while (i + 1 < Text.Length && char.IsWhiteSpace(Text[i + 1]))
			{
				i++;
			}
			Start = i + 1;
		}
		Escape(Output, Text[Start..], false);
	}

	/// <summary>Re-escapes decoded character references for text or double-quoted attributes.</summary>
	/// <param name="Output">Document buffer being assembled.</param>
	/// <param name="Text">Decoded token value.</param>
	/// <param name="Attribute">Whether the value is inside double quotes.</param>
	private static void Escape(ArrayBufferWriter<byte> Output, ReadOnlySpan<char> Text, bool Attribute)
	{
		int i;
		while ((i = Text.IndexOfAny(Escapes)) >= 0)
		{
			Encoding.UTF8.GetBytes(Text[..i], Output);
			ReadOnlySpan<byte> Entity = Text[i] switch
			{
				'&' => "&amp;"u8,
				'<' => Attribute ? "<"u8 : "&lt;"u8,
				'>' => Attribute ? ">"u8 : "&gt;"u8,
				'\u00a0' => "&nbsp;"u8,
				_ => Attribute ? "&quot;"u8 : "\""u8
			};
			Output.Write(Entity);
			Text = Text[(i + 1)..];
		}
		Encoding.UTF8.GetBytes(Text, Output);
	}
}
