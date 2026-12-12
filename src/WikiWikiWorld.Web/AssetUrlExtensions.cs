using Microsoft.AspNetCore.Components;

namespace WikiWikiWorld.Web;

/// <summary>Resolves assets used outside the standard Razor link, script and image tag helpers.</summary>
public static class AssetUrlExtensions
{
	extension(IUrlHelper Url)
	{
		/// <summary>Looks up a shipped asset in the current Razor endpoint's fingerprint map.</summary>
		/// <param name="Path">The path relative to the web root, optionally prefixed with <c>~/</c>.</param>
		/// <returns>The application-relative URL with its content fingerprint when available.</returns>
		public string Asset(string Path)
		{
			if (Path.StartsWith("~/", StringComparison.Ordinal))
			{
				Path = Path[2..];
			}
			ResourceAssetCollection? Assets = Url.ActionContext.HttpContext.GetEndpoint()?.Metadata.GetMetadata<ResourceAssetCollection>();
			return Url.Content($"~/{Assets?[Path] ?? Path}");
		}
	}
}
