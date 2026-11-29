using ImageMagick;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>Generates revision-specific JPEG cards and serves subsequent requests from uploaded-image storage.</summary>
/// <param name="FileStorage">The configured uploaded-image storage.</param>
/// <param name="Logger">Reports image conversion failures that cause a preview to fall back.</param>
public sealed class PublicationShareImageCache(IOptions<FileStorageOptions> FileStorage, ILogger<PublicationShareImageCache> Logger)
{
	private const uint CardWidthPixels = 1200;
	private const uint CardHeightPixels = 630;
	private const ulong MaxSourceAreaPixels = 32_000_000;
	internal const int MaxCardSizeBytes = 550_000;
	private static readonly SemaphoreSlim GenerationGate = new(1);

	/// <summary>Finds or generates a card for an uploaded raster image, with legacy JPEG fallbacks.</summary>
	/// <param name="Canonical">The public article URL used to expand the asset path.</param>
	/// <param name="ImagePath">The app-generated path to a specific uploaded image revision.</param>
	/// <param name="AltText">The description to publish for this artwork.</param>
	/// <param name="IsCover">Whether to preserve the entire image rather than crop it like a header.</param>
	/// <param name="Focus">The vertical crop focus for a header. The default is the top.</param>
	/// <param name="CancellationToken">Cancels waiting for generation and publishing the result.</param>
	/// <returns>A URL for a readable JPEG, or null when this artwork cannot supply a card.</returns>
	public async Task<PublicationShareImage?> GetAsync(Uri Canonical, string? ImagePath, string AltText, bool IsCover,
		string? Focus, CancellationToken CancellationToken)
	{
		const string Prefix = "/sitefiles/";
		if (ImagePath is null || !ImagePath.StartsWith(Prefix, StringComparison.Ordinal)) return null;
		string Relative = Uri.UnescapeDataString(ImagePath[Prefix.Length..]);
		if (Relative.Split('/') is not [string Site, "images", string FileId, string Name]
			|| !int.TryParse(Site, CultureInfo.InvariantCulture, out _) || !Guid.TryParse(FileId, out _)
			|| Path.GetFileName(Name) != Name || Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
		{
			return null;
		}

		string SourcePath = Path.Combine(FileStorage.Value.SiteFilesPath, Site, "images", FileId, Name);
		string Extension = Path.GetExtension(Name).ToLowerInvariant();
		MagickFormat? Format = Extension switch
		{
			".jpg" or ".jpeg" => MagickFormat.Jpeg,
			".png" => MagickFormat.Png,
			".gif" => MagickFormat.Gif,
			".webp" => MagickFormat.WebP,
			".avif" => MagickFormat.Avif,
			_ => null
		};
		string CropFocus = Focus is "center" or "bottom" ? Focus : "top";
		string Suffix = IsCover ? ".cover-social-v3.jpg" : $".header-{CropFocus}-social-v3.jpg";
		string DestinationPath = SourcePath + Suffix;
		if (File.Exists(DestinationPath) || (Format is { } RasterFormat && File.Exists(SourcePath)
			&& await TryGenerateAsync(SourcePath, DestinationPath, RasterFormat, IsCover, CropFocus, CancellationToken)))
		{
			return new PublicationShareImage(new Uri(Canonical, ImagePath + Suffix).AbsoluteUri, AltText,
				(int)CardWidthPixels, (int)CardHeightPixels);
		}

		string LegacySuffix = IsCover ? ".cover-social-v1.jpg" : ".header-social-v1.jpg";
		if (IsSizedJpeg(SourcePath + LegacySuffix))
		{
			return new PublicationShareImage(new Uri(Canonical, ImagePath + LegacySuffix).AbsoluteUri, AltText,
				(int)CardWidthPixels, (int)CardHeightPixels);
		}
		return Format == MagickFormat.Jpeg && IsSizedJpeg(SourcePath)
			? new PublicationShareImage(new Uri(Canonical, ImagePath).AbsoluteUri, AltText,
				(int)CardWidthPixels, (int)CardHeightPixels) : null;
	}

	/// <summary>Checks that a preexisting JPEG meets the same size and layout contract as generated cards.</summary>
	/// <param name="Path">The expected local JPEG filename.</param>
	/// <returns>Whether it is a suitable fallback.</returns>
	private static bool IsSizedJpeg(string Path)
	{
		try
		{
			return new FileInfo(Path) is { Exists: true, Length: > 0 and <= MaxCardSizeBytes }
				&& ImageDimensionReader.ReadDimensions(Path) == ((int)CardWidthPixels, (int)CardHeightPixels);
		}
		catch (Exception Error) when (Error is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	/// <summary>Converts at most one image at a time and atomically publishes the completed JPEG.</summary>
	/// <param name="SourcePath">The original upload on local disk.</param>
	/// <param name="DestinationPath">The immutable card filename for this revision and composition.</param>
	/// <param name="Format">The allowed raster decoder for the source extension.</param>
	/// <param name="IsCover">Whether to fit the whole source inside the card.</param>
	/// <param name="Focus">The normalized vertical crop focus.</param>
	/// <param name="CancellationToken">Cancels waiting and publishing.</param>
	/// <returns>Whether the cache contains a card.</returns>
	private async Task<bool> TryGenerateAsync(string SourcePath, string DestinationPath, MagickFormat Format,
		bool IsCover, string Focus, CancellationToken CancellationToken)
	{
		await GenerationGate.WaitAsync(CancellationToken);
		try
		{
			if (File.Exists(DestinationPath)) return true;
			using FileStream Source = File.OpenRead(SourcePath);
			if (Source.Length > ImageValidationHelper.MaxFileSizeBytes) return false;

			MagickReadSettings Settings = new() { Format = Format, FrameIndex = 0, FrameCount = 1 };
			using MagickImage Image = new();
			Image.Ping(Source, Settings);
			if (Image.Width == 0 || Image.Height == 0 || (ulong)Image.Width * Image.Height > MaxSourceAreaPixels) return false;
			Source.Position = 0;
			CancellationToken.ThrowIfCancellationRequested();
			Image.Read(Source, Settings);
			ComposeCard(Image, IsCover, Focus);

			string TemporaryPath = Path.Combine(Path.GetDirectoryName(DestinationPath)!, $".share-{Guid.NewGuid():N}.tmp");
			try
			{
				foreach (uint Quality in (uint[])[86, 76, 66, 56, 46])
				{
					Image.Quality = Quality;
					await Image.WriteAsync(TemporaryPath, MagickFormat.Jpeg, CancellationToken);
					if (new FileInfo(TemporaryPath).Length > MaxCardSizeBytes) continue;
					CancellationToken.ThrowIfCancellationRequested();
					File.Move(TemporaryPath, DestinationPath, overwrite: true);
					return true;
				}
				return false;
			}
			finally
			{
				File.Delete(TemporaryPath);
			}
		}
		catch (Exception Error) when (Error is MagickException or IOException or UnauthorizedAccessException)
		{
			Logger.LogWarning(Error, "Could not generate publication share image for {ImagePath}.", SourcePath);
			return false;
		}
		finally
		{
			GenerationGate.Release();
		}
	}

	/// <summary>Fits a cover without cropping or fills the card from the selected section of a header.</summary>
	/// <param name="Image">The decoded first frame to transform in place.</param>
	/// <param name="IsCover">Whether to retain all of the artwork.</param>
	/// <param name="Focus">The vertical position to retain when cropping headers.</param>
	private static void ComposeCard(MagickImage Image, bool IsCover, string Focus)
	{
		Image.AutoOrient();
		Image.ColorSpace = ColorSpace.sRGB;
		Image.BackgroundColor = new MagickColor("#181c22");
		if (IsCover)
		{
			Image.Resize(new MagickGeometry(CardWidthPixels, CardHeightPixels) { Greater = true });
			Image.Extent(CardWidthPixels, CardHeightPixels, Gravity.Center);
		}
		else
		{
			// Crop before scaling so extreme source aspect ratios never create an oversized intermediate image.
			uint CropWidthPixels = (uint)Math.Clamp((ulong)Image.Height * CardWidthPixels / CardHeightPixels, 1, Image.Width);
			uint CropHeightPixels = (uint)Math.Clamp((ulong)Image.Width * CardHeightPixels / CardWidthPixels, 1, Image.Height);
			Gravity CropGravity = Focus switch { "center" => Gravity.Center, "bottom" => Gravity.South, _ => Gravity.North };
			Image.Crop(CropWidthPixels, CropHeightPixels, CropGravity);
			Image.ResetPage();
			Image.Resize(new MagickGeometry(CardWidthPixels, CardHeightPixels) { IgnoreAspectRatio = true });
		}
		Image.Alpha(AlphaAction.Remove);
		Image.Strip();
	}
}
