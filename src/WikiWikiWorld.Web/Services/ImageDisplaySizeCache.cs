using System.Collections.Concurrent;
using ImageMagick;

namespace WikiWikiWorld.Web.Services;

/// <summary>The outcome of asking <see cref="ImageDisplaySizeCache"/> for one display size of an upload.</summary>
public enum ImageDisplaySizeResult
{
	/// <summary>The display size exists on disk beside the original and can be served as a static file.</summary>
	Ready,

	/// <summary>The original is no wider than the requested width, so no smaller copy is made; serve the original.</summary>
	OriginalIsNarrower,

	/// <summary>No copy could be made now (busy, unreadable or too large); serve the original instead.</summary>
	Unavailable
}

/// <summary>
/// Makes smaller AVIF copies of uploaded raster images for display, leaving every original upload untouched.
/// Each copy is written once, beside its original revision, and served by the ordinary static-file pipeline after that.
/// </summary>
/// <remarks>
/// Copies are made on demand by <see cref="Infrastructure.ImageDisplaySizeMiddleware"/>. An encode, once asked for,
/// runs to completion in the background even if the request that asked gives up, and requests for the same copy share
/// one encode. At most <see cref="MaxConcurrentEncodes"/> encodes run at once; a request whose copy is not ready within
/// <see cref="MaxWait"/> is told to fall back to the original, so a page full of new covers never hangs, and its copy is
/// there for the next visit.
/// </remarks>
/// <param name="Logger">Reports images that could not be converted.</param>
/// <param name="Lifetime">Stops queued and running encodes when the application shuts down.</param>
public sealed class ImageDisplaySizeCache(ILogger<ImageDisplaySizeCache> Logger, IHostApplicationLifetime Lifetime)
{
	/// <summary>
	/// How many encodes may run at the same time. The AVIF encoder (libheif with libaom) starts its own worker threads,
	/// which ImageMagick's thread limit does not reach, so a single encode can keep both of the production host's two cores
	/// busy. Encoding one at a time stops a burst of new covers from starving page, image and API requests.
	/// </summary>
	private const int MaxConcurrentEncodes = 1;

	/// <summary>
	/// The libaom speed passed as ImageMagick's <c>heic:speed</c> define; higher is faster. Measured on cover scans at
	/// 1280 px, 7 takes about half the CPU time of the default for copies 1–5% larger.
	/// </summary>
	private const string AvifSpeed = "7";

	/// <summary>
	/// The largest JPEG, in pixels, that will be converted. JPEGs are decoded already scaled down by a power of two
	/// (see <see cref="EncodeAsync"/>), so even a 150-megapixel scan needs only a fraction of that in memory.
	/// </summary>
	private const ulong MaxJpegAreaPixels = 150_000_000;

	/// <summary>The largest PNG, WebP or AVIF, in pixels, that will be converted; these decode at full size.</summary>
	private const ulong MaxOtherAreaPixels = 50_000_000;

	/// <summary>The AVIF quality for display copies; about 35–40% smaller than WebP q82 at similar appearance.</summary>
	private const uint AvifQuality = 60;

	/// <summary>How long a request waits for its copy (queue plus encode) before falling back to the original.</summary>
	private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(3);

	/// <summary>Limits concurrent encodes across all requests.</summary>
	private static readonly SemaphoreSlim EncodeGate = new(MaxConcurrentEncodes);

	/// <summary>Encodes queued or running, keyed by destination path, so concurrent requests share one encode.</summary>
	private readonly ConcurrentDictionary<string, Lazy<Task<ImageDisplaySizeResult>>> InFlight = new(StringComparer.Ordinal);

	/// <summary>
	/// Ensures the display copy of <paramref name="SourcePath"/> at <paramref name="WidthPixels"/> exists at
	/// <paramref name="DestinationPath"/>, making it if needed.
	/// </summary>
	/// <param name="SourcePath">The original upload on local disk; it is only read.</param>
	/// <param name="DestinationPath">Where the copy belongs, beside the original.</param>
	/// <param name="Format">The decoder matching the original's extension.</param>
	/// <param name="WidthPixels">The display width to make; already checked against the allowed list.</param>
	/// <param name="CancellationToken">Stops this request waiting; the encode itself carries on for later requests.</param>
	/// <returns>Whether the copy is ready, unnecessary, or not ready within <see cref="MaxWait"/>.</returns>
	/// <exception cref="OperationCanceledException">The request was aborted.</exception>
	public async Task<ImageDisplaySizeResult> EnsureAsync(string SourcePath, string DestinationPath, MagickFormat Format,
		int WidthPixels, CancellationToken CancellationToken)
	{
		if (File.Exists(DestinationPath)) return ImageDisplaySizeResult.Ready;
		Lazy<Task<ImageDisplaySizeResult>> Encode = InFlight.GetOrAdd(DestinationPath, Key => new(() =>
			Task.Run(() => EncodeWhenFreeAsync(SourcePath, Key, Format, (uint)WidthPixels))));
		try
		{
			return await Encode.Value.WaitAsync(MaxWait, CancellationToken);
		}
		catch (TimeoutException)
		{
			return ImageDisplaySizeResult.Unavailable;
		}
	}

	/// <summary>
	/// Waits for an encode slot and makes one copy, independent of any request, then forgets it so a failed copy can
	/// be tried again by a later request.
	/// </summary>
	/// <param name="SourcePath">The original upload.</param>
	/// <param name="DestinationPath">The final copy path, also the in-flight key.</param>
	/// <param name="Format">The decoder for the original.</param>
	/// <param name="WidthPixels">The target width.</param>
	/// <returns>The encode's result; failures are logged and reported as <see cref="ImageDisplaySizeResult.Unavailable"/>.</returns>
	private async Task<ImageDisplaySizeResult> EncodeWhenFreeAsync(string SourcePath, string DestinationPath, MagickFormat Format,
		uint WidthPixels)
	{
		CancellationToken Stopping = Lifetime.ApplicationStopping;
		try
		{
			await EncodeGate.WaitAsync(Stopping);
			try
			{
				// Another encode may have finished the same copy before this one was queued.
				if (File.Exists(DestinationPath)) return ImageDisplaySizeResult.Ready;
				return await EncodeAsync(SourcePath, DestinationPath, Format, WidthPixels, Stopping);
			}
			finally
			{
				EncodeGate.Release();
			}
		}
		catch (OperationCanceledException) when (Stopping.IsCancellationRequested)
		{
			return ImageDisplaySizeResult.Unavailable;
		}
		catch (Exception Error) when (Error is MagickException or IOException or UnauthorizedAccessException)
		{
			Logger.LogWarning(Error, "Could not make the {WidthPixels} px display size of {SourcePath}.", WidthPixels, SourcePath);
			return ImageDisplaySizeResult.Unavailable;
		}
		finally
		{
			InFlight.TryRemove(DestinationPath, out _);
		}
	}

	/// <summary>
	/// Decodes the original, upright and in sRGB, scales it to <paramref name="WidthPixels"/> wide, strips its metadata
	/// and publishes the AVIF atomically, so a reader never sees a partial file.
	/// </summary>
	/// <param name="SourcePath">The original upload.</param>
	/// <param name="DestinationPath">The final copy path.</param>
	/// <param name="Format">The decoder for the original.</param>
	/// <param name="WidthPixels">The target width.</param>
	/// <param name="CancellationToken">Cancels the encode, on shutdown, before the copy is published.</param>
	/// <returns><see cref="ImageDisplaySizeResult.Ready"/>, or another result when no copy should be made.</returns>
	private static async Task<ImageDisplaySizeResult> EncodeAsync(string SourcePath, string DestinationPath, MagickFormat Format,
		uint WidthPixels, CancellationToken CancellationToken)
	{
		if (!File.Exists(SourcePath)) return ImageDisplaySizeResult.Unavailable;
		using FileStream Source = File.OpenRead(SourcePath);
		if (Source.Length > ImageValidationHelper.MaxFileSizeBytes) return ImageDisplaySizeResult.Unavailable;

		MagickReadSettings Settings = new() { Format = Format, FrameIndex = 0, FrameCount = 1 };
		using MagickImage Image = new();
		Image.Ping(Source, Settings);
		ulong MaxAreaPixels = Format == MagickFormat.Jpeg ? MaxJpegAreaPixels : MaxOtherAreaPixels;
		if (Image.Width == 0 || Image.Height == 0 || (ulong)Image.Width * Image.Height > MaxAreaPixels)
			return ImageDisplaySizeResult.Unavailable;
		if (Math.Max(Image.Width, Image.Height) <= WidthPixels) return ImageDisplaySizeResult.OriginalIsNarrower;

		// Let the JPEG decoder scale down by a power of two first. A square hint keeps both sides at least the target
		// width, so the result is still wide enough whichever way the photo is rotated.
		if (Format == MagickFormat.Jpeg)
			Settings.SetDefine(MagickFormat.Jpeg, "size", $"{WidthPixels}x{WidthPixels}");

		Source.Position = 0;
		CancellationToken.ThrowIfCancellationRequested();
		Image.Read(Source, Settings);
		Image.AutoOrient();
		if (Image.Width <= WidthPixels) return ImageDisplaySizeResult.OriginalIsNarrower;

		if (Image.GetColorProfile() is not null || Image.ColorSpace == ColorSpace.CMYK)
			Image.TransformColorSpace(ColorProfiles.SRGB);
		Image.Resize(WidthPixels, 0);
		Image.Strip();
		Image.Quality = AvifQuality;
		Image.Settings.SetDefine("heic:speed", AvifSpeed);

		string TemporaryPath = Path.Combine(Path.GetDirectoryName(DestinationPath)!, $".display-{Guid.NewGuid():N}.tmp");
		try
		{
			await Image.WriteAsync(TemporaryPath, MagickFormat.Avif, CancellationToken);
			CancellationToken.ThrowIfCancellationRequested();
			File.Move(TemporaryPath, DestinationPath, overwrite: true);
			return ImageDisplaySizeResult.Ready;
		}
		finally
		{
			File.Delete(TemporaryPath);
		}
	}
}
