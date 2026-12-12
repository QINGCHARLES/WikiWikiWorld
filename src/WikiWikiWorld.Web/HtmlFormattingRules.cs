using System.Collections.Frozen;

namespace WikiWikiWorld.Web;

/// <summary>Shared whitespace and empty-element rules for both HTML serializers.</summary>
internal static class HtmlFormattingRules
{
	internal static readonly FrozenSet<string> Inline = new[]
	{
		"a", "abbr", "b", "bdi", "bdo", "br", "cite", "code", "data", "dfn", "em", "i", "img", "input", "kbd",
		"label", "mark", "q", "s", "samp", "small", "span", "strong", "sub", "sup", "time", "u", "var", "wbr",
		"button", "select", "textarea", "option", "svg", "path", "circle", "rect", "line", "polyline",
		"polygon", "text", "g", "defs", "symbol", "use"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	internal static readonly FrozenSet<string> Layout = new[]
	{
		"html", "head", "body", "div", "main", "section", "article", "header", "footer", "ul", "ol", "dl",
		"table", "thead", "tbody", "tfoot", "tr", "nav", "aside", "form", "fieldset", "figure", "select",
		"optgroup", "svg", "g", "defs", "symbol"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	internal static readonly FrozenSet<string> Content = new[]
	{
		"p", "h1", "h2", "h3", "h4", "h5", "h6", "li", "dt", "dd", "th", "td", "blockquote", "figcaption",
		"option", "label", "legend", "button", "caption", "summary"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

	internal static readonly FrozenSet<string> Removable = new[]
	{
		"p", "h1", "h2", "h3", "h4", "h5", "h6", "li", "dt", "dd", "blockquote", "figcaption"
	}.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}
