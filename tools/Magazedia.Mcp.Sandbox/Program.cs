using System.ComponentModel;
using ModelContextProtocol;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;

WebApplicationBuilder Builder = WebApplication.CreateBuilder(args);
Builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 2 * 1024 * 1024);
Builder.Services.AddMcpServer().WithHttpTransport(o =>
{
	o.SessionMode = HttpServerSessionMode.Stateless;
}).WithTools(new TestArticles()).WithTools(new TestCovers());
WebApplication App = Builder.Build();
App.MapMcp("/mcp");
await App.RunAsync("http://127.0.0.1:5188");

/// <summary>Shares a bounded, disposable collection across stateless MCP calls until shutdown.</summary>
[McpServerToolType]
internal sealed class TestArticles
{
	private readonly Lock Gate = new();
	private readonly Dictionary<string, string> Articles = new(StringComparer.OrdinalIgnoreCase)
	{
		["Vogue"] = "Sample A. Vogue covers fashion and culture.",
		["British Vogue"] = "Sample B. British Vogue is a UK fashion magazine.",
		["Vogue Italia"] = "Sample C. Vogue Italia is an Italian fashion magazine."
	};

	/// <summary>Finds sample and newly saved titles without changing the collection.</summary>
	/// <param name="Query">Part of a title, ignoring case.</param>
	/// <returns>Matching titles for use with get_article.</returns>
	[McpServerTool(Name = "search_articles", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Search temporary Magazedia sandbox titles by substring.")]
	public string[] SearchArticles(string Query)
	{
		lock (Gate)
		{
			return [.. Articles.Keys.Where(x => x.Contains(Query, StringComparison.OrdinalIgnoreCase))];
		}
	}

	/// <summary>Reads a single temporary article by its exact title.</summary>
	/// <param name="Title">Title returned by search_articles.</param>
	/// <returns>The stored text.</returns>
	/// <exception cref="McpException">The title is absent.</exception>
	[McpServerTool(Name = "get_article", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Read a temporary sandbox article by exact title.")]
	public string GetArticle(string Title)
	{
		lock (Gate)
		{
			return Articles.TryGetValue(Title, out string? Text) ? Text : throw new McpException("Title not found.");
		}
	}

	/// <summary>Applies the same limits as a batch to one temporary article.</summary>
	/// <param name="Title">Title to create or replace.</param>
	/// <param name="Text">New article body.</param>
	/// <returns>Number of saved articles.</returns>
	[McpServerTool(Name = "save_test_article", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Create or replace one article in shared temporary memory only.")]
	public string SaveTestArticle(string Title, string Text) => PublishTestCollection([new(Title, Text)]);

	/// <summary>Validates the whole batch before making any changes visible to readers.</summary>
	/// <param name="Items">One to five articles with unique titles.</param>
	/// <returns>Number of saved articles.</returns>
	/// <exception cref="McpException">Invalid input or collection capacity exceeded.</exception>
	[McpServerTool(Name = "publish_test_collection", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Create or replace 1 to 5 sandbox articles together in shared temporary memory only.")]
	public string PublishTestCollection(TestArticle[] Items)
	{
		if (Items.Length is < 1 or > 5 || Items.Any(x => x is null || string.IsNullOrWhiteSpace(x.Title)
			|| x.Title.Length > 120 || string.IsNullOrWhiteSpace(x.Text) || x.Text.Length > 2000)
			|| Items.DistinctBy(x => x.Title, Articles.Comparer).Count() != Items.Length)
		{
			throw new McpException("Use 1–5 distinct titles (1–120 characters) and bodies (1–2000 characters).");
		}

		lock (Gate)
		{
			if (Articles.Count + Items.Count(x => !Articles.ContainsKey(x.Title)) > 100)
			{
				throw new McpException("Sandbox limit of 100 titles reached.");
			}

			foreach (TestArticle Item in Items)
			{
				Articles[Item.Title] = Item.Text;
			}
		}
		return $"Saved {Items.Length} article(s) in temporary memory.";
	}
}

/// <summary>Contains only the editable fields for a temporary article.</summary>
/// <param name="Title">Case-insensitive collection key.</param>
/// <param name="Text">Complete replacement text.</param>
internal sealed record TestArticle(string Title, string Text);
