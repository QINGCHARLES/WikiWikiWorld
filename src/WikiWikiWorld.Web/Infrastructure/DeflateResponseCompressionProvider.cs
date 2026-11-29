using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace WikiWikiWorld.Web.Infrastructure;

/// <summary>Provides the zlib-wrapped HTTP deflate content coding requested by Meta's crawler.</summary>
internal sealed class DeflateResponseCompressionProvider : ICompressionProvider
{
	/// <inheritdoc/>
	public string EncodingName => "deflate";

	/// <inheritdoc/>
	public bool SupportsFlush => true;

	/// <inheritdoc/>
	public Stream CreateStream(Stream OutputStream) => new ZLibStream(OutputStream, CompressionLevel.Fastest, leaveOpen: true);
}
