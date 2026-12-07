using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace WikiWikiWorld.Web.Services;

/// <summary>Validates local MP4 uploads and writes a small JPEG of the first decoded video frame.</summary>
internal static class VideoUploadProcessor
{
	/// <summary>Probes the actual streams and writes a poster from the same non-attachment video stream.</summary>
	/// <param name="VideoPath">The private staging path of an MP4 upload.</param>
	/// <param name="PosterPath">The staging path for the generated JPEG.</param>
	/// <param name="CancellationToken">Cancels probing and decoding if the request is abandoned.</param>
	/// <returns>A task that completes after a JPEG is written.</returns>
	/// <exception cref="VideoUploadException">The MP4 is unsupported or video processing fails.</exception>
	internal static async Task CreatePosterAsync(string VideoPath, string PosterPath, CancellationToken CancellationToken)
	{
		string Probe = await RunAsync("ffprobe",
			["-v", "error", "-protocol_whitelist", "file", "-f", "mov", "-show_entries",
				"format_tags=major_brand:stream=index,codec_name,codec_type,width,height:stream_disposition=attached_pic",
				"-of", "json", VideoPath], CancellationToken);

		using JsonDocument Metadata = JsonDocument.Parse(Probe);
		JsonElement Root = Metadata.RootElement;
		if (!Root.TryGetProperty("format", out JsonElement Format) || !Format.TryGetProperty("tags", out JsonElement Tags)
			|| !Tags.TryGetProperty("major_brand", out JsonElement Brand)
			|| Brand.GetString() is not ("isom" or "iso2" or "iso4" or "iso5" or "iso6" or "iso8" or "iso9" or "avc1" or "mp41" or "mp42" or "dash" or "M4V "))
		{
			throw new VideoUploadException("Choose an MP4 video encoded with H.264 and optional AAC audio.");
		}

		int? VideoStream = null;
		foreach (JsonElement Stream in Root.GetProperty("streams").EnumerateArray())
		{
			string? Kind = Stream.GetProperty("codec_type").GetString();
			Stream.TryGetProperty("codec_name", out JsonElement Codec);
			string? CodecName = Codec.ValueKind == JsonValueKind.String ? Codec.GetString() : null;
			if (Kind == "audio" && CodecName != "aac")
			{
				throw new VideoUploadException("Use AAC audio in MP4 uploads.");
			}
			if (Kind != "video" || Stream.GetProperty("disposition").GetProperty("attached_pic").GetInt32() != 0) continue;
			if (CodecName != "h264" || VideoStream.HasValue
				|| Stream.GetProperty("width").GetInt32() is <= 0 or > 4096
				|| Stream.GetProperty("height").GetInt32() is <= 0 or > 4096)
			{
				throw new VideoUploadException("Choose an MP4 with one H.264 video track up to 4096 pixels per side.");
			}
			VideoStream = Stream.GetProperty("index").GetInt32();
		}
		if (VideoStream is not int Index)
		{
			throw new VideoUploadException("The MP4 must contain a playable video track.");
		}

		await RunAsync("ffmpeg",
			["-nostdin", "-v", "error", "-xerror", "-protocol_whitelist", "file", "-f", "mov", "-threads", "2",
				"-i", VideoPath, "-map", $"0:{Index.ToString(CultureInfo.InvariantCulture)}",
				"-frames:v", "1", "-vf", "scale=640:640:force_original_aspect_ratio=decrease:force_divisible_by=2:reset_sar=1",
				"-filter_threads", "1", "-threads", "1", "-c:v", "mjpeg", "-f", "image2", "-update", "1", PosterPath],
			CancellationToken);
		if (!File.Exists(PosterPath) || new FileInfo(PosterPath).Length == 0)
		{
			throw new VideoUploadException("The MP4 does not contain a decodable video frame.");
		}
	}

	/// <summary>Runs a media tool without a shell and stops it if the request or processing deadline expires.</summary>
	/// <param name="Executable">The media tool expected on the server's executable path.</param>
	/// <param name="Arguments">The individual process arguments.</param>
	/// <param name="CancellationToken">Cancels the process on request cancellation.</param>
	/// <returns>Standard output from the tool.</returns>
	/// <exception cref="VideoUploadException">The executable is missing, times out, or rejects the media.</exception>
	private static async Task<string> RunAsync(string Executable, string[] Arguments, CancellationToken CancellationToken)
	{
		CancellationToken.ThrowIfCancellationRequested();
		ProcessStartInfo StartInfo = new(Executable)
		{
			UseShellExecute = false,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};
		foreach (string Argument in Arguments) StartInfo.ArgumentList.Add(Argument);

		using Process Process = new() { StartInfo = StartInfo };
		try
		{
			Process.Start();
		}
		catch (Win32Exception Failure)
		{
			throw new VideoUploadException("Video processing is unavailable on this server.", Failure);
		}

		using CancellationTokenSource Deadline = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
		Deadline.CancelAfter(TimeSpan.FromSeconds(30));
		Task<string> Output = Process.StandardOutput.ReadToEndAsync();
		Task Errors = Process.StandardError.BaseStream.CopyToAsync(Stream.Null);
		try
		{
			await Process.WaitForExitAsync(Deadline.Token);
			await Errors;
			if (Process.ExitCode != 0)
			{
				throw new VideoUploadException("The MP4 could not be read. Check that it plays before uploading it again.");
			}
			return await Output;
		}
		catch (OperationCanceledException)
		{
			if (!Process.HasExited) Process.Kill(entireProcessTree: true);
			await Process.WaitForExitAsync();
			await Task.WhenAll(Output, Errors);
			CancellationToken.ThrowIfCancellationRequested();
			throw new VideoUploadException("Video processing took too long. Try uploading a shorter clip.");
		}
	}
}

/// <summary>Reports a video upload failure with a message that is safe to show to the uploader.</summary>
/// <param name="Message">The explanation shown to the uploader.</param>
/// <param name="InnerException">The underlying server failure when available.</param>
internal sealed class VideoUploadException(string Message, Exception? InnerException = null) : Exception(Message, InnerException);
