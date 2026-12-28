#:package ModelContextProtocol.Core@2.5.0
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

Uri Endpoint = new((await File.ReadAllTextAsync(".local/gemini-dev/Gemini-url.txt")).Trim());
using HttpClient Http = new();
using HttpResponseMessage Anonymous = await Http.PostAsync(new Uri(Endpoint, "/mcp"), null);
if (Anonymous.IsSuccessStatusCode)
{
	throw new InvalidOperationException("Unprotected development endpoint.");
}
HttpClientTransport Transport = new(new() { Endpoint = Endpoint, TransportMode = HttpTransportMode.StreamableHttp });
await using McpClient Client = await McpClient.CreateAsync(Transport);
IList<McpClientTool> Tools = await Client.ListToolsAsync();
Console.WriteLine($"Discovered {Tools.Count} tools.");
foreach (string Name in new[] { "create_article", "publish_cover", "update_article", "render_issue" })
{
	if (Tools.Single(x => x.Name == Name).ProtocolTool.Annotations?.ReadOnlyHint != false)
	{
		throw new InvalidOperationException($"Expected a write annotation for {Name}.");
	}
}

/// <summary>Requires a successful JSON tool response, without logging the private endpoint.</summary>
/// <param name="Name">MCP tool name.</param>
/// <param name="Arguments">Values sent to the development server.</param>
/// <returns>Tool result for contract checks.</returns>
async Task<JsonElement> CallAsync(string Name, Dictionary<string, object?> Arguments)
{
	CallToolResult Reply = await Client.CallToolAsync(Name, Arguments);
	if (Reply.IsError == true)
	{
		throw new InvalidOperationException(Name);
	}
	return JsonElement.Parse(Reply.Content.OfType<TextContentBlock>().Single().Text);
}

JsonElement Sources = await CallAsync("list_sources", []);
JsonElement Craft = Sources.EnumerateArray().Single(x => x.GetProperty("File").GetString() == "Craft - Vol. 4.pdf");
JsonElement Parent = await CallAsync("get_article", new() { ["Slug"] = "craft" });
JsonElement Guide = await CallAsync("get_writing_instructions", new() { ["Guide"] = "issue", ["Part"] = 1 });
if (Craft.GetProperty("SourceId").GetString()?.Length != 64 || Parent.GetProperty("Title").GetString() != "Craft"
	|| !Guide.GetProperty("Text").GetString()!.Contains("Magazedia issue", StringComparison.Ordinal))
{
	throw new InvalidOperationException("Unexpected source, publication or guide.");
}
CallToolResult Invalid = await Client.CallToolAsync("get_article", new Dictionary<string, object?> { ["Slug"] = "../auth/token" });
if (Invalid.IsError != true)
{
	throw new InvalidOperationException("Invalid path accepted.");
}
Console.WriteLine("CRAFT development connection verified.");

string SourceId = Craft.GetProperty("SourceId").GetString()!;
JsonElement Render = await CallAsync("render_issue", new() { ["SourceId"] = SourceId });
JsonElement Cover = await CallAsync("prepare_cover", new()
{
	["SourceId"] = SourceId, ["IssueSlug"] = "craft-vol-4", ["Page"] = 1, ["Alternate"] = 0
});
string DirectoryPath = Render.GetProperty("Pages").GetString()!;
foreach ((string Tool, Dictionary<string, object?> Arguments, string[] Paths) in new (string, Dictionary<string, object?>, string[])[]
{
	("view_pages", new() { ["SourceId"] = SourceId, ["FirstPage"] = 1, ["Count"] = 3 },
		[.. Enumerable.Range(1, 3).Select(i => Path.Combine(DirectoryPath, $"page-{i:000}.jpg"))]),
	("view_cover", new() { ["CoverId"] = Cover.GetProperty("CoverId").GetString() }, [Cover.GetProperty("Preview").GetString()!])
})
{
	CallToolResult Reply = await Client.CallToolAsync(Tool, Arguments);
	ImageContentBlock[] Images = [.. Reply.Content.OfType<ImageContentBlock>()];
	if (Reply.IsError == true || Images.Length != Paths.Length)
	{
		throw new InvalidOperationException($"Missing images for {Tool}.");
	}
	for (int i = 0; i < Paths.Length; i++)
	{
		byte[] Expected = await File.ReadAllBytesAsync(Paths[i]);
		if (Images[i].MimeType != "image/jpeg" || !Images[i].DecodedData.Span.SequenceEqual(Expected))
		{
			throw new InvalidOperationException($"JPEG mismatch for {Tool}.");
		}
	}
	Console.WriteLine($"{Tool} verified {Images.Length} identical JPEGs.");
}
CallToolResult OutOfRange = await Client.CallToolAsync("view_pages", new Dictionary<string, object?>
{
	["SourceId"] = SourceId, ["FirstPage"] = 180, ["Count"] = 2
});
if (OutOfRange.IsError != true)
{
	throw new InvalidOperationException("Out-of-range page request accepted.");
}
