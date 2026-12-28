using System.ComponentModel;
using System.Security.Cryptography;
using ModelContextProtocol;
using ModelContextProtocol.Server;

/// <summary>Retains one opaque JPEG per title in memory without serving uploaded data publicly.</summary>
[McpServerToolType]
internal sealed class TestCovers
{
	private readonly Lock Gate = new();
	private readonly Dictionary<string, byte[]> Covers = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Checks a JPEG envelope and source digest before replacing the sandbox copy.</summary>
	/// <param name="Title">Issue title identifying the cover.</param>
	/// <param name="JpegBase64">Standard Base64 of the JPEG file without a data URI prefix.</param>
	/// <param name="Sha256">Hex digest computed from the original JPEG bytes.</param>
	/// <returns>Receipt calculated from the retained bytes.</returns>
	/// <exception cref="McpException">Invalid input, mismatched digest or full sandbox.</exception>
	[McpServerTool(Name = "upload_test_cover", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Save or replace a temporary JPEG cover. Supply Title, JpegBase64 (raw Base64, up to 1 MiB decoded) and Sha256 (local JPEG hex digest).")]
	public string UploadTestCover(string Title, string JpegBase64, string Sha256)
	{
		byte[] Bytes;
		try
		{
			Bytes = Convert.FromBase64String(JpegBase64);
		}
		catch (FormatException)
		{
			throw new McpException("Expected standard Base64 with no prefix.");
		}

		return StoreCover(Title, Bytes, Sha256);
	}

	/// <summary>Redeems a local approval once. The client cannot choose the approved file contents or destination.</summary>
	/// <param name="Title">Exact issue title in the approval.</param>
	/// <param name="FileName">Simple JPEG name in the dedicated inbox.</param>
	/// <param name="Code">One-time code from the local approval file.</param>
	/// <returns>Stored byte count and checksum.</returns>
	/// <exception cref="McpException">Approval failed or the image could not be stored.</exception>
	[McpServerTool(Name = "upload_local_cover", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Redeem a local one-time approval to save a staged JPEG in the sandbox. Pass Title, FileName and Code from the local .upload.json file. Never send image bytes.")]
	public string UploadLocalCover(string Title, string FileName, string Code)
	{
		const string Folder = @"D:\Temp\MagazediaUploads";
		const string Denied = "Invalid, missing, expired or used cover approval.";
		if (FileName.Length is < 5 or > 104 || !FileName.EndsWith(".jpg", StringComparison.Ordinal)
			|| FileName[..^4].Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-'))
			|| Code.Length != 32 || !Code.All(char.IsAsciiHexDigit))
		{
			throw new McpException(Denied);
		}

		string PathName = Path.Combine(Folder, FileName);
		string GrantPath = PathName + ".upload.json";
		lock (Gate)
		{
			try
			{
				if (File.GetAttributes(Folder).HasFlag(FileAttributes.ReparsePoint)
					|| File.GetAttributes(GrantPath).HasFlag(FileAttributes.ReparsePoint))
				{
					throw new McpException(Denied);
				}
				CoverApproval? Grant = System.Text.Json.JsonSerializer.Deserialize<CoverApproval>(File.ReadAllBytes(GrantPath));
				if (Grant is null || Grant.Title != Title || Grant.FileName != FileName || Grant.ExpiresUtc <= DateTimeOffset.UtcNow
					|| !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(Code), Convert.FromHexString(Grant.Code))
					|| File.GetAttributes(PathName).HasFlag(FileAttributes.ReparsePoint))
				{
					throw new McpException(Denied);
				}
				using FileStream Image = File.OpenRead(PathName);
				if (Image.Length > 1024 * 1024)
				{
					throw new McpException(Denied);
				}
				byte[] Bytes = new byte[Image.Length];
				Image.ReadExactly(Bytes);
				string Receipt = StoreCover(Title, Bytes, Grant.Sha256);
				File.Delete(GrantPath);
				return Receipt;
			}
			catch (Exception Error) when (Error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or FormatException)
			{
				throw new McpException(Denied);
			}
		}
	}

	/// <summary>Local authorization issued by ApproveCover.ps1 for a single staged image.</summary>
	private sealed record CoverApproval(string Title, string FileName, string Code, string Sha256, DateTimeOffset ExpiresUtc);

	/// <summary>Checks the envelope and source digest before retaining either type of upload.</summary>
	/// <param name="Title">Issue title identifying the cover.</param>
	/// <param name="Bytes">Complete JPEG payload.</param>
	/// <param name="Sha256">Expected hexadecimal digest.</param>
	/// <returns>Stored size and digest.</returns>
	/// <exception cref="McpException">Invalid image, mismatched digest or exhausted capacity.</exception>
	private string StoreCover(string Title, byte[] Bytes, string Sha256)
	{
		if (string.IsNullOrWhiteSpace(Title) || Title.Length > 120 || Bytes.Length > 1024 * 1024
			|| Bytes is not [0xff, 0xd8, 0xff, .., 0xff, 0xd9])
		{
			throw new McpException("Supply a title of 1–120 characters and a JPEG up to 1 MiB.");
		}
		if (!string.Equals(Convert.ToHexString(SHA256.HashData(Bytes)), Sha256, StringComparison.OrdinalIgnoreCase))
		{
			throw new McpException("SHA-256 mismatch. The cover was not saved.");
		}

		lock (Gate)
		{
			if (Covers.Count >= 10 && !Covers.ContainsKey(Title))
			{
				throw new McpException("Sandbox limit of ten covers reached.");
			}
			Covers[Title] = Bytes;
		}
		return GetTestCover(Title);
	}

	/// <summary>Recomputes the checksum without disclosing image data to other tunnel users.</summary>
	/// <param name="Title">Issue title used for upload.</param>
	/// <returns>Stored byte count and SHA-256 in hexadecimal.</returns>
	/// <exception cref="McpException">No upload exists for the requested title.</exception>
	[McpServerTool(Name = "get_test_cover", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Verify a temporary cover by Title. Returns byte count and SHA-256.")]
	public string GetTestCover(string Title)
	{
		lock (Gate)
		{
			if (!Covers.TryGetValue(Title, out byte[]? Bytes))
			{
				throw new McpException("Cover not found.");
			}
			return $"{Bytes.Length} bytes, SHA-256 {Convert.ToHexString(SHA256.HashData(Bytes))}";
		}
	}
}
