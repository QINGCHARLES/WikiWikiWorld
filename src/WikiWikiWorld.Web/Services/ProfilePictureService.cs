using ImageMagick;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>Publishes a normalized square portrait for a shared account using the existing per-site URLs.</summary>
/// <param name="Context">Tracks the account whose picture changes.</param>
/// <param name="Storage">Root of the public site files.</param>
/// <param name="Sites">Every site that renders the shared portrait.</param>
public sealed class ProfilePictureService(WikiWikiWorldDbContext Context, IOptions<FileStorageOptions> Storage, IOptions<SiteConfiguration> Sites)
{
	/// <summary>Re-encodes the browser crop and changes the account only after every site has its copy.</summary>
	/// <param name="OwnerId">Verified signed-in profile owner's identifier.</param>
	/// <param name="Picture">The submitted crop, never the original photo.</param>
	/// <param name="CancellationToken">Cancels storage and database work.</param>
	/// <returns>False for a missing or invalid crop, true after the account update commits.</returns>
	public async Task<bool> SaveAsync(Guid OwnerId, IFormFile? Picture, CancellationToken CancellationToken)
	{
		if (Picture is null || Picture.Length is 0 or > 2 * 1024 * 1024)
			return false;

		byte[] Png;
		try
		{
			using Stream Source = Picture.OpenReadStream();
			MagickReadSettings Settings = new() { Format = MagickFormat.Png, FrameCount = 1 };
			using MagickImage Image = new();
			Image.Ping(Source, Settings);
			if (Image.Width != 512 || Image.Height != 512)
				return false;

			Source.Position = 0;
			Image.Read(Source, Settings);
			Image.Strip();
			Png = Image.ToByteArray(MagickFormat.Png);
		}
		catch (MagickException)
		{
			return false;
		}

		User Owner = await Context.Users.SingleAsync(u => u.Id == OwnerId, CancellationToken);
		Guid PictureId = Guid.NewGuid();
		foreach (SiteInfo Site in Sites.Value.Sites)
		{
			string Folder = Path.Combine(Storage.Value.SiteFilesPath, Site.SiteId.ToString(CultureInfo.InvariantCulture), "profilepics");
			Directory.CreateDirectory(Folder);
			await File.WriteAllBytesAsync(Path.Combine(Folder, $"{PictureId}.png"), Png, CancellationToken);
		}

		Owner.ProfilePicGuid = PictureId;
		await Context.SaveChangesAsync(CancellationToken);
		return true;
	}
}
