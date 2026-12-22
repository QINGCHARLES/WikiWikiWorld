using System.Text.RegularExpressions;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>
/// Helper for generating URL slugs.
/// </summary>
public static partial class SlugHelper
{
    /// <summary>
    /// Generates a URL-friendly slug from the input string.
    /// </summary>
    /// <param name="input">The input string to slugify.</param>
    /// <returns>A URL-friendly slug.</returns>
    public static string GenerateSlug(string input) => Generate(input, RemoveInvalidCharsRegex());

	/// <summary>
	/// Normalizes an authored reference to an existing page or file, such as a <c>CoverImage=</c> value. Unlike
	/// <see cref="GenerateSlug"/> it keeps letters and digits of every script, because stored slugs can contain them
	/// (<c>cover-of-grøss-vol-1</c>).
	/// </summary>
	/// <param name="Reference">The authored slug or title, without a <c>file:</c> prefix.</param>
	/// <returns>The slug to look up, or an empty string when nothing usable remains.</returns>
	public static string NormalizeReference(string Reference) =>
		Generate(Reference.Normalize(System.Text.NormalizationForm.FormC), RemoveNonReferenceCharsRegex());

	/// <summary>Lowercases text, removes disallowed characters and joins the words with single hyphens.</summary>
	/// <param name="input">The text to convert.</param>
	/// <param name="InvalidChars">Matches the characters to remove.</param>
	/// <returns>The slug, which can be empty.</returns>
    private static string Generate(string input, Regex InvalidChars)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        // 1. Convert to lowercase
        string slug = input.ToLowerInvariant();

        // 2. Remove invalid characters (keep only alphanumeric and hyphens)
        // Note: The debug output showed "Cover of GQ Style (USA) - Summer 2017" -> "cover-of-gq-style-usa-summer-2017"
        // Parentheses were removed.
        slug = InvalidChars.Replace(slug, "");

        // 3. Replace spaces with hyphens
        slug = slug.Replace(" ", "-");

        // 4. Collapse multiple hyphens
        slug = CollapseHyphensRegex().Replace(slug, "-");

        // 5. Trim hyphens from start and end
        slug = slug.Trim('-');

        return slug;
    }

    /// <summary>
    /// Gets a compiled regex that matches invalid characters for slugs.
    /// </summary>
    /// <returns>A regex that matches non-alphanumeric, non-space, non-hyphen characters.</returns>
    [GeneratedRegex(@"[^a-z0-9\s-]", RegexOptions.Compiled)]
    private static partial Regex RemoveInvalidCharsRegex();

	/// <summary>Matches everything except letters, combining marks and numbers of any script, spaces and hyphens.</summary>
	/// <returns>The generated expression.</returns>
	[GeneratedRegex(@"[^\p{L}\p{M}\p{N}\s-]")]
	private static partial Regex RemoveNonReferenceCharsRegex();

    /// <summary>
    /// Gets a compiled regex that matches multiple consecutive hyphens.
    /// </summary>
    /// <returns>A regex that matches one or more consecutive hyphens.</returns>
    [GeneratedRegex(@"-+", RegexOptions.Compiled)]
    private static partial Regex CollapseHyphensRegex();
}
