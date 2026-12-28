using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;

HostApplicationBuilder Builder = Host.CreateApplicationBuilder(args);
Builder.Logging.ClearProviders();
Builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
Builder.Services.AddSingleton(_ => new HttpClient(new HttpClientHandler
{
	AllowAutoRedirect = false,
	UseProxy = false
})
{
	BaseAddress = new Uri("https://localhost:7126/api/"),
	DefaultRequestHeaders = { Host = "en.magazedia.com.localhost:7126" },
	Timeout = TimeSpan.FromSeconds(15)
});
Builder.Services.AddMcpServer().WithStdioServerTransport().WithTools<ArticleTools>();
await Builder.Build().RunAsync();

/// <summary>Reads public articles from the local English development edition only.</summary>
[McpServerToolType]
internal sealed class ArticleTools
{
	/// <summary>Limits matches and omits snippets to keep discovery responses small.</summary>
	/// <param name="Query">Words to find in titles or article bodies.</param>
	/// <param name="Client">Client bound to the local edition.</param>
	/// <param name="CancellationToken">Cancels the API request.</param>
	/// <returns>Up to ten titles and slugs in search order.</returns>
	[McpServerTool(Name = "search_articles", ReadOnly = true, Destructive = false)]
	[Description("Search local development Magazedia articles. Returns up to ten titles and slugs.")]
	public static async Task<string> SearchArticles([Description("Search words")] string Query, HttpClient Client, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(Query))
		{
			throw new McpException("Enter search words.");
		}

		JsonElement Results = await ReadAsync(Client, $"search?Q={Uri.EscapeDataString(Query.Trim())}", CancellationToken);
		return JsonSerializer.Serialize(Results.EnumerateArray().Take(10).Select(x => new
		{
			Title = x.GetProperty("Title"),
			UrlSlug = x.GetProperty("UrlSlug")
		}));
	}

	/// <summary>Returns only editorial fields from the current revision.</summary>
	/// <param name="Slug">One article slug without a URL or path prefix.</param>
	/// <param name="Client">Client bound to the local edition.</param>
	/// <param name="CancellationToken">Cancels the API request.</param>
	/// <returns>Revision ID, title, slug and original Markdown.</returns>
	[McpServerTool(Name = "get_article", ReadOnly = true, Destructive = false)]
	[Description("Read current article Markdown and revision ID from local development Magazedia.")]
	public static async Task<string> GetArticle([Description("Article slug, e.g. vogue")] string Slug, HttpClient Client, CancellationToken CancellationToken)
	{
		if (string.IsNullOrWhiteSpace(Slug) || Slug is "." or ".." || Slug.IndexOfAny(['/', '\\', '?', '#', '%']) >= 0)
		{
			throw new McpException("Supply one article slug, such as vogue.");
		}

		JsonElement Article = await ReadAsync(Client, $"article/{Uri.EscapeDataString(Slug)}", CancellationToken);
		return JsonSerializer.Serialize(new
		{
			Id = Article.GetProperty("Id"),
			Title = Article.GetProperty("Title"),
			UrlSlug = Article.GetProperty("UrlSlug"),
			Text = Article.GetProperty("Text")
		});
	}

	/// <summary>Reports local API failures without returning raw server error pages.</summary>
	/// <param name="Client">Client bound to the local edition.</param>
	/// <param name="Path">Relative API path built by a tool.</param>
	/// <param name="CancellationToken">Cancels the API request.</param>
	/// <returns>The successful JSON response.</returns>
	/// <exception cref="McpException">The development API is unavailable or rejected the request.</exception>
	private static async Task<JsonElement> ReadAsync(HttpClient Client, string Path, CancellationToken CancellationToken)
	{
		try
		{
			using HttpResponseMessage Response = await Client.GetAsync(Path, CancellationToken);
			if (!Response.IsSuccessStatusCode)
			{
				throw new McpException($"Development API returned HTTP {(int)Response.StatusCode}.");
			}

			return JsonSerializer.Deserialize<JsonElement>(await Response.Content.ReadAsByteArrayAsync(CancellationToken));
		}
		catch (HttpRequestException)
		{
			throw new McpException("Check the development site on port 7126 and its HTTPS certificate.");
		}
		catch (OperationCanceledException) when (!CancellationToken.IsCancellationRequested)
		{
			throw new McpException("Development API timed out.");
		}
	}
}
