namespace WikiWikiWorld.Web.Helpers;

/// <summary>
/// Builds the canonical, revision-aware storage path and public URL for file images.
/// </summary>
/// <remarks>
/// Files are stored per revision so that uploading a new revision never overwrites
/// an older one. The layout is
/// <c>{SiteId}/images/{CanonicalFileId}/{RevisionId}{extension}</c>, where
/// <c>RevisionId</c> is the <see cref="WikiWikiWorld.Data.Models.FileRevision.Id"/>.
/// This is the single source of truth for that layout; both the on-disk path and the
/// served URL are derived from <see cref="BuildImageRelativePath"/>.
/// </remarks>
public static class ImageUrlHelper
{
	/// <summary>
	/// Builds the path of an image relative to a site's <c>images</c> directory,
	/// e.g. <c>{CanonicalFileId}/{RevisionId}.jpg</c>.
	/// </summary>
	/// <param name="CanonicalFileId">The canonical file identifier.</param>
	/// <param name="RevisionId">The file revision identifier (<see cref="WikiWikiWorld.Data.Models.FileRevision.Id"/>).</param>
	/// <param name="Filename">The original filename, used only for its extension.</param>
	/// <returns>The forward-slash relative path under the site's <c>images</c> directory.</returns>
	public static string BuildImageRelativePath(Guid CanonicalFileId, int RevisionId, string Filename)
		=> $"{CanonicalFileId}/{RevisionId}{Path.GetExtension(Filename)}";

	/// <summary>
	/// Builds the site-relative URL for a specific file revision's image.
	/// </summary>
	/// <param name="SiteId">The site identifier.</param>
	/// <param name="CanonicalFileId">The canonical file identifier.</param>
	/// <param name="RevisionId">The file revision identifier (<see cref="WikiWikiWorld.Data.Models.FileRevision.Id"/>).</param>
	/// <param name="Filename">The original filename, used only for its extension.</param>
	/// <returns>The absolute, site-relative URL (e.g. <c>/sitefiles/1/images/{guid}/42.jpg</c>).</returns>
	public static string BuildImageUrl(int SiteId, Guid CanonicalFileId, int RevisionId, string Filename)
		=> $"/sitefiles/{SiteId}/images/{BuildImageRelativePath(CanonicalFileId, RevisionId, Filename)}";

	/// <summary>
	/// The widths, in pixels, of the smaller AVIF copies the site makes of uploaded raster images for display.
	/// </summary>
	/// <remarks>
	/// The original upload is never changed. A display size exists only when it is narrower than the original;
	/// <see cref="Infrastructure.ImageDisplaySizeMiddleware"/> makes each one the first time it is requested and
	/// refuses any width not listed here. 960 serves 3× phones: a one-column home cover there needs about 890 pixels,
	/// and without it an original narrower than 1280 pixels was sent whole.
	/// </remarks>
	public static readonly IReadOnlyList<int> DisplayWidthsPixels = [640, 960, 1280, 1920];

	/// <summary>The suffix format appended to an original image URL to name one of its display sizes.</summary>
	private const string DisplaySizeSuffixFormat = ".w{0}.avif";

	/// <summary>
	/// Reports whether display sizes can be made from an upload with this filename. Only still raster formats
	/// qualify; SVG stays vector and GIF may be animated, so both are always served as uploaded.
	/// </summary>
	/// <param name="Filename">The stored or original filename; only its extension is examined.</param>
	/// <returns><see langword="true"/> for JPEG, PNG, WebP and AVIF uploads.</returns>
	public static bool CanMakeDisplaySizes(string Filename)
		=> Path.GetExtension(Filename).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp" or ".avif";

	/// <summary>
	/// Builds the URL of one display size of an image revision, e.g. <c>/sitefiles/1/images/{guid}/42.jpg.w640.avif</c>.
	/// </summary>
	/// <param name="OriginalUrl">The original revision URL from <see cref="BuildImageUrl"/>.</param>
	/// <param name="WidthPixels">One of <see cref="DisplayWidthsPixels"/>.</param>
	/// <returns>The display-size URL, stored beside the original so later requests are plain static files.</returns>
	public static string BuildDisplaySizeUrl(string OriginalUrl, int WidthPixels)
		=> OriginalUrl + string.Format(CultureInfo.InvariantCulture, DisplaySizeSuffixFormat, WidthPixels);

	/// <summary>
	/// Builds an <c>srcset</c> value offering the display sizes narrower than the original, followed by the
	/// original itself at its true width, so each browser downloads only as many pixels as it will show.
	/// </summary>
	/// <param name="SiteId">The site identifier.</param>
	/// <param name="CanonicalFileId">The canonical file identifier.</param>
	/// <param name="RevisionId">The file revision identifier.</param>
	/// <param name="Filename">The stored filename, used for its extension.</param>
	/// <param name="OriginalWidthPixels">The original's recorded width, or <see langword="null"/> when unknown.</param>
	/// <returns>
	/// The <c>srcset</c> value, or <see langword="null"/> when the width is unknown, the format is not resized, or
	/// the original is no wider than the smallest display size. Callers then keep the plain original <c>src</c>.
	/// </returns>
	public static string? BuildSrcSet(int SiteId, Guid CanonicalFileId, int RevisionId, string Filename, int? OriginalWidthPixels)
	{
		if (OriginalWidthPixels is not int OriginalWidth || OriginalWidth <= DisplayWidthsPixels[0] || !CanMakeDisplaySizes(Filename))
			return null;

		string OriginalUrl = BuildImageUrl(SiteId, CanonicalFileId, RevisionId, Filename);
		StringBuilder Candidates = new();
		foreach (int Width in DisplayWidthsPixels)
		{
			if (Width >= OriginalWidth) break;
			Candidates.Append(CultureInfo.InvariantCulture, $"{BuildDisplaySizeUrl(OriginalUrl, Width)} {Width}w, ");
		}
		Candidates.Append(CultureInfo.InvariantCulture, $"{OriginalUrl} {OriginalWidth}w");
		return Candidates.ToString();
	}
}
