using System.Security.Cryptography;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Loads the keys that sign and encrypt login tokens, creating them on first use. They live in the data folder beside
/// the Data Protection keys because the container's own files are replaced on every release.
/// </summary>
/// <remarks>Losing a file ends logins in progress and magazedia.org sessions, nothing more: a new key is made at the next start.</remarks>
public static class SignInKeys
{
	/// <summary>The RSA key length.</summary>
	private const int KeySizeBits = 2048;

	/// <summary>Reads a key from the folder, or creates and saves one.</summary>
	/// <param name="Folder">The private key folder.</param>
	/// <param name="Name">The key's file name without extension.</param>
	/// <returns>The key, which the caller keeps for the life of the application.</returns>
	public static RSA LoadOrCreate(string Folder, string Name)
	{
		Directory.CreateDirectory(Folder);
		string FilePath = Path.Combine(Folder, $"{Name}.pem");
		RSA Key = RSA.Create(KeySizeBits);
		if (File.Exists(FilePath))
		{
			Key.ImportFromPem(File.ReadAllText(FilePath));
			return Key;
		}

		// Written under another name and moved, so a crash cannot leave half a key behind.
		string TemporaryPath = $"{FilePath}.new";
		FileStreamOptions Options = new() { Mode = FileMode.Create, Access = FileAccess.Write, Options = FileOptions.WriteThrough };
		if (!OperatingSystem.IsWindows())
			Options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
		using (StreamWriter Writer = new(TemporaryPath, Options))
		{
			Writer.Write(Key.ExportPkcs8PrivateKeyPem());
		}

		File.Move(TemporaryPath, FilePath);
		return Key;
	}
}
