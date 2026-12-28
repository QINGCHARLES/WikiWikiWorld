#:package ModelContextProtocol.Core@2.5.0
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

StdioClientTransport Transport = new(new()
{
	Command = Path.GetFullPath("tools/Magazedia.Mcp/bin/Release/net11.0/Magazedia.Mcp.exe")
});
await using McpClient Client = await McpClient.CreateAsync(Transport);
IList<McpClientTool> Tools = await Client.ListToolsAsync();
foreach (McpClientTool Tool in Tools)
{
	Console.WriteLine($"{Tool.Name} {Tool.JsonSchema}");
}
if (Tools.Count != 2)
{
	throw new InvalidOperationException("Expected only the two read tools.");
}

foreach ((string Name, string Key, string Value, bool ExpectError) in new[]
{
	("search_articles", "Query", "Vogue", false),
	("get_article", "Slug", "vogue", false),
	("get_article", "Slug", "../search", true),
	("get_article", "Slug", "missing-article-mcp-smoke-2be31", true)
})
{
	CallToolResult Result = await Client.CallToolAsync(Name, new Dictionary<string, object?> { [Key] = Value });
	string Text = Result.Content.OfType<TextContentBlock>().First().Text;
	Console.WriteLine($"{Name} {Text[..Math.Min(Text.Length, 100)]}");
	if ((Result.IsError == true) != ExpectError || (!ExpectError && !Text.Contains("Vogue", StringComparison.OrdinalIgnoreCase)))
	{
		throw new InvalidOperationException($"Unexpected response for {Value}.");
	}
}
