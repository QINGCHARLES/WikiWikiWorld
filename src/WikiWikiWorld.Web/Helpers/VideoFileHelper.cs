namespace WikiWikiWorld.Web.Helpers;

/// <summary>Identifies supported video files and names their revision-specific JPEG posters.</summary>
public static class VideoFileHelper
{
	/// <summary>The canonical MIME type of validated MP4 uploads.</summary>
	public const string ContentType = "video/mp4";

	/// <summary>The file picker values for supported video uploads.</summary>
	public const string AcceptedFileTypes = ContentType + ",.mp4";

	/// <summary>The suffix appended to an original file's revision path or URL to locate its generated poster.</summary>
	public const string PosterSuffix = ".poster.jpg";

	/// <summary>Identifies the MP4 format from the filename before content validation.</summary>
	/// <param name="Filename">The original filename.</param>
	/// <returns>Whether the filename has the supported video extension.</returns>
	public static bool IsMp4(string Filename) =>
		Path.GetExtension(Filename).Equals(".mp4", StringComparison.OrdinalIgnoreCase);
}
