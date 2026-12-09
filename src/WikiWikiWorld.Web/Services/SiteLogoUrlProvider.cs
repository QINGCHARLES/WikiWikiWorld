using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Builds the header logo's URL with a version taken from the file's content, so replacing a site's
/// <c>logo.svg</c> in the data folder changes its URL and browsers drop the copy they cached for 30 days.
/// </summary>
/// <remarks>
/// The logo lives in the persistent data folder, outside <c>wwwroot</c>, so <c>asp-append-version</c> cannot see it.
/// Each call checks the file's size and write time; the file is hashed again only when either changes.
/// </remarks>
public sealed class SiteLogoUrlProvider(IOptions<FileStorageOptions> FileStorage)
{
	private readonly ConcurrentDictionary<int, LogoVersion> Versions = new();

	/// <summary>
	/// Returns the root-relative URL of a site's header logo, with <c>?v=</c> and a content hash when the file exists.
	/// </summary>
	/// <param name="SiteId">The site whose logo to link; a value of zero or less means site 1.</param>
	/// <returns>The logo URL; without a version when the file is missing or cannot be read.</returns>
	public string GetUrl(int SiteId)
	{
		int Site = SiteId > 0 ? SiteId : 1;
		string Url = $"/sitefiles/{Site}/logo.svg";
		FileInfo Info = new(Path.Combine(FileStorage.Value.SiteFilesPath, Site.ToString(System.Globalization.CultureInfo.InvariantCulture), "logo.svg"));
		if (!Info.Exists)
			return Url;

		if (Versions.TryGetValue(Site, out LogoVersion? Known) && Known.LengthBytes == Info.Length && Known.LastWriteUtc == Info.LastWriteTimeUtc)
			return $"{Url}?v={Known.Hash}";

		string? Hash = HashFile(Info.FullName);
		if (Hash is null)
			return Url;

		Versions[Site] = new LogoVersion(Info.Length, Info.LastWriteTimeUtc, Hash);
		return $"{Url}?v={Hash}";
	}

	/// <summary>
	/// Hashes a file's bytes with SHA-256 and returns the first 16 characters of the base64url digest.
	/// </summary>
	/// <param name="FilePath">The absolute path of the file.</param>
	/// <returns>The short hash, or <see langword="null"/> when the file vanished or could not be read.</returns>
	private static string? HashFile(string FilePath)
	{
		try
		{
			using FileStream Stream = File.OpenRead(FilePath);
			return WebEncoders.Base64UrlEncode(SHA256.HashData(Stream))[..16];
		}
		catch (Exception Error) when (Error is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>The size, write time and content hash last seen for a site's logo.</summary>
	/// <param name="LengthBytes">The file size in bytes when it was hashed.</param>
	/// <param name="LastWriteUtc">The file's last write time, in UTC, when it was hashed.</param>
	/// <param name="Hash">The short content hash used as the URL version.</param>
	private sealed record LogoVersion(long LengthBytes, DateTime LastWriteUtc, string Hash);
}
