using System.Text.RegularExpressions;
using ImageMagick;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>
/// Makes a missing display size of an uploaded image on its first request, then lets the <c>/sitefiles</c>
/// static-file middleware that follows serve it like any other upload.
/// </summary>
/// <remarks>
/// It handles only GET and HEAD requests for <c>/sitefiles/{site}/images/{file}/{revision}.{ext}.w{width}.avif</c>
/// whose width is one of <see cref="ImageUrlHelper.DisplayWidthsPixels"/>, so a request cannot make an arbitrary
/// size. Copies already on disk pass straight through. When no copy can be made, the request is redirected to the
/// original upload (not cached, so a later request can still make the copy). Everything else passes through unchanged.
/// </remarks>
/// <param name="Next">The rest of the pipeline, starting with the <c>/sitefiles</c> static files.</param>
/// <param name="Cache">Makes the copies.</param>
/// <param name="FileStorage">Locates uploaded files on disk.</param>
public sealed partial class ImageDisplaySizeMiddleware(RequestDelegate Next, ImageDisplaySizeCache Cache,
	IOptions<FileStorageOptions> FileStorage)
{
	/// <summary>Handles one request, making the display size first when it is requested and missing.</summary>
	/// <param name="Context">The current request.</param>
	/// <returns>A task that completes when the response has been handled.</returns>
	public async Task InvokeAsync(HttpContext Context)
	{
		if ((!HttpMethods.IsGet(Context.Request.Method) && !HttpMethods.IsHead(Context.Request.Method))
			|| Context.Request.Path.Value is not string RequestPath
			|| DisplaySizePath().Match(RequestPath) is not { Success: true } Match
			|| !int.TryParse(Match.Groups["Width"].ValueSpan, CultureInfo.InvariantCulture, out int WidthPixels)
			|| !ImageUrlHelper.DisplayWidthsPixels.Contains(WidthPixels))
		{
			await Next(Context);
			return;
		}

		string Directory = Path.Combine(FileStorage.Value.SiteFilesPath, Match.Groups["Site"].Value, "images", Match.Groups["File"].Value);
		string Name = Match.Groups["Name"].Value;
		string DestinationPath = Path.Combine(Directory, Path.GetFileName(RequestPath));
		string SourcePath = Path.Combine(Directory, Name);
		if (File.Exists(DestinationPath) || !File.Exists(SourcePath))
		{
			await Next(Context);
			return;
		}

		MagickFormat Format = Path.GetExtension(Name).ToLowerInvariant() switch
		{
			".jpg" or ".jpeg" => MagickFormat.Jpeg,
			".png" => MagickFormat.Png,
			".webp" => MagickFormat.WebP,
			_ => MagickFormat.Avif
		};
		ImageDisplaySizeResult Result = await Cache.EnsureAsync(SourcePath, DestinationPath, Format, WidthPixels, Context.RequestAborted);
		if (Result == ImageDisplaySizeResult.Ready)
		{
			await Next(Context);
			return;
		}

		Context.Response.Headers[HeaderNames.CacheControl] = "no-store";
		Context.Response.Redirect(RequestPath[..^Match.Groups["Suffix"].Length]);
	}

	/// <summary>
	/// Matches a display-size URL: site number, file GUID, the original's revision filename with a raster extension,
	/// and the width suffix. Numeric revision names and the GUID shape keep the path inside one file's directory.
	/// </summary>
	/// <returns>The compiled pattern.</returns>
	[GeneratedRegex(@"^/sitefiles/(?<Site>[0-9]{1,9})/images/(?<File>[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})/(?<Name>[0-9]{1,10}\.(?i:jpe?g|png|webp|avif))(?<Suffix>\.w(?<Width>[0-9]{3,4})\.avif)$")]
	private static partial Regex DisplaySizePath();
}
