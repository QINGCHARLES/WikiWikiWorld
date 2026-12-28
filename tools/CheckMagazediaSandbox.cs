#:package ModelContextProtocol.Core@2.5.0
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

HttpClientTransport Transport = new(new() { Endpoint = new Uri(args.Single()), TransportMode = HttpTransportMode.StreamableHttp });
await using McpClient Client = await McpClient.CreateAsync(Transport);
Console.WriteLine((await Client.ListToolsAsync()).Count);
foreach ((string Name, Dictionary<string, object?> Input, string Expected) in new (string, Dictionary<string, object?>, string)[]
{
	("search_articles", new() { ["Query"] = "Vogue" }, "Vogue Italia"),
	("save_test_article", new() { ["Title"] = "Probe", ["Text"] = "First" }, "Saved 1"),
	("get_article", new() { ["Title"] = "Probe" }, "First"),
	("publish_test_collection", new() { ["Items"] = System.Text.Json.JsonElement.Parse("""[{"title":"Probe 1","text":"One"},{"title":"Probe 2","text":"Two"},{"title":"Probe 3","text":"Three"},{"title":"Probe 4","text":"Four"},{"title":"Probe 5","text":"Body 5"}]""") }, "Saved 5"),
	("get_article", new() { ["Title"] = "Probe 5" }, "Body 5")
})
{
	CallToolResult Result = await Client.CallToolAsync(Name, Input);
	string Output = string.Join(", ", Result.Content.OfType<TextContentBlock>().Select(x => x.Text));
	Console.WriteLine($"{Name} {Output}");
	if (Result.IsError == true || !Output.Contains(Expected, StringComparison.Ordinal))
	{
		throw new InvalidOperationException(Name);
	}
}
