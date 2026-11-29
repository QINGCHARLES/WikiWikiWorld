using ImageMagick;
using ImageMagick.Drawing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises the production decoder, JPEG composition and persistent share-card cache.</summary>
public sealed class PublicationShareImageCacheTests
{
	/// <summary>Checks that uploaded cover formats generate a JPEG once and retain the entire cover.</summary>
	/// <param name="Extension">The uploaded revision's extension.</param>
	/// <param name="Format">The source codec to exercise.</param>
	/// <returns>The asynchronous verification.</returns>
	[Theory]
	[InlineData("webp", MagickFormat.WebP)]
	[InlineData("avif", MagickFormat.Avif)]
	public async Task CoverGeneratesAndReusesRevisionCard(string Extension, MagickFormat Format)
	{
		DirectoryInfo Root = Directory.CreateTempSubdirectory();
		try
		{
			(string DirectoryPath, string UrlPath, PublicationShareImageCache Cache) = CreateCache(Root);
			string Name = $"323.{Extension}";
			using MagickImage Source = new(MagickColors.Red, 400, 800);
			Source.Write(Path.Combine(DirectoryPath, Name), Format);
			Uri Canonical = new("https://en.magazedia.example/issue");
			CancellationToken CancellationToken = CancellationToken.None;
			PublicationShareImage? First = await Cache.GetAsync(Canonical, UrlPath + Name, "Cover", true, null, CancellationToken);
			Assert.NotNull(First);
			Assert.EndsWith(".cover-social-v3.jpg", First.Url, StringComparison.Ordinal);
			string JpegPath = Path.Combine(DirectoryPath, Name + ".cover-social-v3.jpg");
			using MagickImage Card = new(JpegPath);
			Assert.Equal((1200u, 630u, MagickFormat.Jpeg), (Card.Width, Card.Height, Card.Format));
			using IPixelCollection<byte> Pixels = Card.GetPixels();
			Assert.InRange(Pixels.GetPixel(0, 0).GetChannel(0), 20, 28);
			Assert.InRange(Pixels.GetPixel(600, 10).GetChannel(0), 240, 255);
			Assert.InRange(Pixels.GetPixel(600, 619).GetChannel(0), 240, 255);
			File.SetLastWriteTimeUtc(JpegPath, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
			DateTime CachedTimestamp = File.GetLastWriteTimeUtc(JpegPath);
			PublicationShareImage? Second = await Cache.GetAsync(Canonical, UrlPath + Name, "Cover", true, null, CancellationToken);
			Assert.Equal(First, Second);
			Assert.Equal(CachedTimestamp, File.GetLastWriteTimeUtc(JpegPath));
		}
		finally
		{
			Root.Delete(recursive: true);
		}
	}

	/// <summary>Checks that changing a header's crop focus produces a different URL and crop.</summary>
	/// <returns>The asynchronous verification.</returns>
	[Fact]
	public async Task HeaderFocusChangesCropAndCacheKey()
	{
		DirectoryInfo Root = Directory.CreateTempSubdirectory();
		try
		{
			(string DirectoryPath, string UrlPath, PublicationShareImageCache Cache) = CreateCache(Root);
			const string Name = "324.png";
			using MagickImage Source = new(MagickColors.Red, 320, 640);
			new Drawables().FillColor(MagickColors.Blue).Rectangle(0, 320, 319, 639).Draw(Source);
			Source.Write(Path.Combine(DirectoryPath, Name), MagickFormat.Png);
			Uri Canonical = new("https://en.magazedia.example/publication");
			CancellationToken CancellationToken = CancellationToken.None;
			PublicationShareImage? Top = await Cache.GetAsync(Canonical, UrlPath + Name, "Header", false, null, CancellationToken);
			PublicationShareImage? Bottom = await Cache.GetAsync(Canonical, UrlPath + Name, "Header", false, "bottom", CancellationToken);
			Assert.NotNull(Top);
			Assert.NotNull(Bottom);
			Assert.EndsWith(".header-top-social-v3.jpg", Top.Url, StringComparison.Ordinal);
			Assert.EndsWith(".header-bottom-social-v3.jpg", Bottom.Url, StringComparison.Ordinal);
			using MagickImage TopCard = new(Path.Combine(DirectoryPath, Name + ".header-top-social-v3.jpg"));
			using MagickImage BottomCard = new(Path.Combine(DirectoryPath, Name + ".header-bottom-social-v3.jpg"));
			using IPixelCollection<byte> TopPixels = TopCard.GetPixels();
			using IPixelCollection<byte> BottomPixels = BottomCard.GetPixels();
			Assert.InRange(TopPixels.GetPixel(600, 315).GetChannel(0), 240, 255);
			Assert.InRange(BottomPixels.GetPixel(600, 315).GetChannel(2), 240, 255);
		}
		finally
		{
			Root.Delete(recursive: true);
		}
	}

	/// <summary>Checks that a JPEG too large on its first encode is reduced before it can enter the cache.</summary>
	/// <returns>The asynchronous verification.</returns>
	[Fact]
	public async Task DenseArtworkIsReencodedToFitTheByteBudget()
	{
		DirectoryInfo Root = Directory.CreateTempSubdirectory();
		try
		{
			(string DirectoryPath, string UrlPath, PublicationShareImageCache Cache) = CreateCache(Root);
			const string Name = "325.png";
			using MagickImage Source = new(MagickColors.Gray, 1200, 630);
			Source.AddNoise(NoiseType.Random);
			Source.Threshold(new Percentage(50));
			Source.Strip();
			Source.Quality = 86;
			Assert.True(Source.ToByteArray(MagickFormat.Jpeg).Length > PublicationShareImageCache.MaxCardSizeBytes);
			Source.Write(Path.Combine(DirectoryPath, Name), MagickFormat.Png);
			PublicationShareImage? Card = await Cache.GetAsync(new Uri("https://en.magazedia.example/article"),
				UrlPath + Name, "Dense artwork", false, "top", CancellationToken.None);
			Assert.NotNull(Card);
			string CardPath = Path.Combine(DirectoryPath, Name + ".header-top-social-v3.jpg");
			Assert.InRange(new FileInfo(CardPath).Length, 1, PublicationShareImageCache.MaxCardSizeBytes);
			using MagickImage CachedImage = new(CardPath);
			Assert.Equal((1200u, 630u, MagickFormat.Jpeg), (CachedImage.Width, CachedImage.Height, CachedImage.Format));
		}
		finally
		{
			Root.Delete(recursive: true);
		}
	}

	/// <summary>Creates the upload layout used by the app without writing to the development site.</summary>
	/// <param name="Root">An isolated fixture directory.</param>
	/// <returns>The image directory, its request path and a configured cache.</returns>
	private static (string DirectoryPath, string UrlPath, PublicationShareImageCache Cache) CreateCache(DirectoryInfo Root)
	{
		string Relative = $"1/images/{Guid.NewGuid()}/";
		string DirectoryPath = Directory.CreateDirectory(Path.Combine(Root.FullName, Relative)).FullName;
		PublicationShareImageCache Cache = new(Options.Create(new FileStorageOptions { SiteFilesPath = Root.FullName }),
			NullLogger<PublicationShareImageCache>.Instance);
		return (DirectoryPath, "/sitefiles/" + Relative, Cache);
	}
}
