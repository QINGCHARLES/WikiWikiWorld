using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AngleSharp.Html.Parser;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

/// <summary>Serializes development publishing and keeps user-provided content out of process arguments.</summary>
[McpServerToolType]
internal sealed class PublishingTools
{
	private readonly SemaphoreSlim Serial = new(1, 1);

	/// <summary>Returns complete rendered pages in reading order for visual inspection in Gemini.</summary>
	/// <param name="SourceId">Approved PDF fingerprint returned by list_sources.</param>
	/// <param name="FirstPage">One-based PDF page index.</param>
	/// <param name="Count">Number of consecutive pages, from one to three.</param>
	/// <param name="CancellationToken">Cancels validation and JPEG reads.</param>
	/// <returns>Native MCP image blocks with page labels.</returns>
	[McpServerTool(Name = "view_pages", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("See actual JPEG images after render_issue. Request one to three consecutive PDF pages, numbered from 1.")]
	public Task<CallToolResult> ViewPages(string SourceId, int FirstPage, int Count = 1, CancellationToken CancellationToken = default) =>
		ImagesAsync("view_pages", new { SourceId, FirstPage, Count }, FirstPage, CancellationToken);

	/// <summary>Displays the exact prepared cover for comparison with the corresponding PDF page.</summary>
	/// <param name="CoverId">Handle from prepare_cover.</param>
	/// <param name="CancellationToken">Cancels validation and JPEG reads.</param>
	/// <returns>The verified original JPEG as a native image block.</returns>
	[McpServerTool(Name = "view_cover", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("See the actual prepared JPEG image for a CoverId before publishing.")]
	public Task<CallToolResult> ViewCover(string CoverId, CancellationToken CancellationToken) =>
		ImagesAsync("view_cover", new { CoverId }, null, CancellationToken);

	/// <summary>Converts only worker-approved image files to SDK image content without exposing paths.</summary>
	/// <param name="Action">Fixed review operation.</param>
	/// <param name="Input">Source or cover handle and requested range.</param>
	/// <param name="FirstPage">First page label, or null for a prepared cover.</param>
	/// <param name="CancellationToken">Cancels the request.</param>
	/// <returns>Alternating labels and JPEGs in source order.</returns>
	private async Task<CallToolResult> ImagesAsync(string Action, object Input, int? FirstPage, CancellationToken CancellationToken)
	{
		string[] Files = JsonSerializer.Deserialize<string[]>(await RunAsync(Action, Input, CancellationToken))!;
		List<ContentBlock> Blocks = [];
		for (int i = 0; i < Files.Length; i++)
		{
			Blocks.Add(new TextContentBlock { Text = FirstPage is null ? "Prepared cover" : $"PDF page {FirstPage + i}" });
			Blocks.Add(ImageContentBlock.FromBytes(await File.ReadAllBytesAsync(Files[i], CancellationToken), "image/jpeg"));
		}
		return new CallToolResult { Content = Blocks };
	}

	/// <summary>Renders an approved PDF into the local visual review directory and checks page continuity.</summary>
	/// <param name="SourceId">PDF fingerprint from list_sources.</param>
	/// <param name="CancellationToken">Cancels the render.</param>
	/// <returns>Local directory and verified page count.</returns>
	[McpServerTool(Name = "render_issue", ReadOnly = false, Destructive = false, OpenWorld = false)]
	[Description("Prepare an approved PDF for visual review. Call view_pages with the same SourceId to see actual images.")]
	public Task<string> RenderIssue(string SourceId, CancellationToken CancellationToken) =>
		RunAsync("render_issue", new { SourceId }, CancellationToken);

	/// <summary>Apply the repository issue naming rules before preparing the cover.</summary>
	/// <param name="Publication">Exact publication title.</param>
	/// <param name="Designation">Printed designation.</param>
	/// <param name="Country">Country for seasonal issues.</param>
	/// <param name="Numbering">Publication numbering template.</param>
	/// <param name="Display">Publication heading with logo if applicable.</param>
	/// <param name="CancellationToken">Cancels processing.</param>
	/// <returns>Proposed title, display title, slug and ambiguities.</returns>
	[McpServerTool(Name = "normalize_issue", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Apply issue_titles.py to the exact publication title and printed designation.")]
	public Task<string> NormalizeIssue(string Publication, string Designation, string? Country = null,
		string? Numbering = null, string? Display = null, CancellationToken CancellationToken = default) =>
		RunAsync("normalize_issue", new { Publication, Designation, Country, Numbering, Display }, CancellationToken);

	/// <summary>List approved local PDFs and their source IDs.</summary>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "list_sources", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("List approved local PDFs and their source IDs.")]
	public Task<string> ListSources(CancellationToken CancellationToken = default) =>
		RunAsync("list_sources", new { }, CancellationToken);

	/// <summary>Read one section of common, issue, magazine, brand or procedure. Start with Part 1 and read through Parts.</summary>
	/// <param name="Guide">Prompt identifier.</param>
	/// <param name="Part">One-based chunk number.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "get_writing_instructions", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Read one section of common, issue, magazine, brand or procedure. Start with Part 1 and read through Parts.")]
	public Task<string> GetWritingInstructions(string Guide, int Part, CancellationToken CancellationToken = default) =>
		RunAsync("get_writing_instructions", new { Guide, Part }, CancellationToken);

	/// <summary>Find English development titles by keywords.</summary>
	/// <param name="Query">Search words.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "search_articles", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Find English development titles by keywords.")]
	public Task<string> SearchArticles(string Query, CancellationToken CancellationToken = default) =>
		RunAsync("search_articles", new { Query }, CancellationToken);

	/// <summary>Read development Markdown, article metadata and current revision ID.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "get_article", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Read development Markdown, article metadata and current revision ID.")]
	public Task<string> GetArticle(string Slug, CancellationToken CancellationToken = default) =>
		RunAsync("get_article", new { Slug }, CancellationToken);

	/// <summary>Read development revision history for a slug.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "get_history", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Read development revision history for a slug.")]
	public Task<string> GetHistory(string Slug, CancellationToken CancellationToken = default) =>
		RunAsync("get_history", new { Slug }, CancellationToken);

	/// <summary>Check development file metadata by bare slug.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "get_file", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Check development file metadata by bare slug.")]
	public Task<string> GetFile(string Slug, CancellationToken CancellationToken = default) =>
		RunAsync("get_file", new { Slug }, CancellationToken);

	/// <summary>List trusted domains and earlier development proposals.</summary>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "list_trusted_domains", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("List trusted domains and earlier development proposals.")]
	public Task<string> ListTrustedDomains(CancellationToken CancellationToken = default) =>
		RunAsync("list_trusted_domains", new { }, CancellationToken);

	/// <summary>Propose an eligible official domain for review on development only.</summary>
	/// <param name="Domain">Official hostname.</param>
	/// <param name="Reason">Reason for the change.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "propose_domain", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Propose an eligible official domain for review on development only.")]
	public Task<string> ProposeDomain(string Domain, string Reason, CancellationToken CancellationToken = default) =>
		RunAsync("propose_domain", new { Domain, Reason }, CancellationToken);

	/// <summary>Extract the specified PDF page and return a local preview path and CoverId. Alternate is zero for the main cover.</summary>
	/// <param name="SourceId">PDF fingerprint.</param>
	/// <param name="Page">One-based PDF page.</param>
	/// <param name="IssueSlug">Target issue slug.</param>
	/// <param name="Alternate">Cover variant index.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "prepare_cover", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Extract the specified PDF page and return a local preview path and CoverId. Alternate is zero for the main cover.")]
	public Task<string> PrepareCover(string SourceId, int Page, string IssueSlug, int Alternate, CancellationToken CancellationToken = default) =>
		RunAsync("prepare_cover", new { SourceId, Page, IssueSlug, Alternate }, CancellationToken);

	/// <summary>Create or verify the development File article after visually checking the local preview. Supply a one-sentence description.</summary>
	/// <param name="CoverId">Prepared image identifier.</param>
	/// <param name="IssueTitle">Title of the issue.</param>
	/// <param name="Description">File article body.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "publish_cover", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Create or verify the development File article after visually checking the local preview. Supply a one-sentence description.")]
	public Task<string> PublishCover(string CoverId, string IssueTitle, string Description, CancellationToken CancellationToken = default) =>
		RunAsync("publish_cover", new { CoverId, IssueTitle, Description }, CancellationToken);

	/// <summary>Check draft and current prompt versions without publishing. Versions example common=37,issue=37.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="Title">Article title.</param>
	/// <param name="Text">Complete Markdown body.</param>
	/// <param name="Versions">Prompt name and version pairs.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "validate_article", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Check draft and current prompt versions without publishing. Versions example common=37,issue=37.")]
	public Task<string> ValidateArticle(string Slug, string Title, string Text, string Versions, CancellationToken CancellationToken = default) =>
		RunAsync("validate_article", new { Slug, Title, Text, Versions }, CancellationToken);

	/// <summary>Publish new Markdown on development with the prompt versions you read. Supply DisplayTitle only if different.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="Title">Article title.</param>
	/// <param name="Text">Complete Markdown body.</param>
	/// <param name="Reason">Reason for the change.</param>
	/// <param name="Versions">Prompt name and version pairs.</param>
	/// <param name="DisplayTitle">Optional display title.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "create_article", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Publish new Markdown on development with the prompt versions you read. Supply DisplayTitle only if different.")]
	public Task<string> CreateArticle(string Slug, string Title, string Text, string Reason, string Versions, string? DisplayTitle = null, CancellationToken CancellationToken = default) =>
		RunAsync("create_article", new { Slug, Title, Text, Reason, Versions, DisplayTitle }, CancellationToken);

	/// <summary>Replace development Markdown based on a specific revision, preserving metadata. Read and merge if stale.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="ExpectedRevisionId">ID from the last read.</param>
	/// <param name="Text">Complete Markdown body.</param>
	/// <param name="Reason">Reason for the change.</param>
	/// <param name="Versions">Prompt name and version pairs.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "update_article", ReadOnly = false, Destructive = true, OpenWorld = false)]
	[Description("Replace development Markdown based on a specific revision, preserving metadata. Read and merge if stale.")]
	public Task<string> UpdateArticle(string Slug, int ExpectedRevisionId, string Text, string Reason, string Versions, CancellationToken CancellationToken = default) =>
		RunAsync("update_article", new { Slug, ExpectedRevisionId, Text, Reason, Versions }, CancellationToken);

	/// <summary>Check current development revision, visible title, blocks, links, warnings and persisted intent.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "verify_publication", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Check current development revision, visible title, blocks, links, warnings and persisted intent.")]
	public Task<string> VerifyPublication(string Slug, CancellationToken CancellationToken = default) =>
		RunAsync("verify_publication", new { Slug }, CancellationToken);

	/// <summary>Read saved draft and last receipt for recovery by slug.</summary>
	/// <param name="Slug">Bare English article slug.</param>
	/// <param name="CancellationToken">Cancels the pending request.</param>
	/// <returns>Development result as JSON.</returns>
	[McpServerTool(Name = "get_progress", ReadOnly = true, Destructive = false, OpenWorld = false)]
	[Description("Read saved draft and last receipt for recovery by slug.")]
	public Task<string> GetProgress(string Slug, CancellationToken CancellationToken = default) =>
		RunAsync("get_progress", new { Slug }, CancellationToken);

	/// <summary>Runs only the fixed development worker, terminating its children on timeout or cancellation.</summary>
	/// <param name="Action">Server-defined operation name.</param>
	/// <param name="Input">Typed arguments serialized on standard input.</param>
	/// <param name="CancellationToken">Cancels waiting or execution.</param>
	/// <returns>Tool output with additional rendered-page checks when requested.</returns>
	/// <exception cref="McpException">The worker rejected the request or failed.</exception>
	private async Task<string> RunAsync(string Action, object Input, CancellationToken CancellationToken)
	{
		await Serial.WaitAsync(CancellationToken);
		try
		{
			using CancellationTokenSource Limit = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
			Limit.CancelAfter(TimeSpan.FromMinutes(3));
			using Process Worker = new()
			{
				StartInfo = new("python")
				{
					ArgumentList = { "-I", "-X", "utf8", "tools/Magazedia.Publisher/worker.py", Action },
					RedirectStandardInput = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					StandardInputEncoding = new UTF8Encoding(false),
					StandardOutputEncoding = Encoding.UTF8,
					UseShellExecute = false,
					CreateNoWindow = true
				}
			};
			Worker.StartInfo.Environment.Remove("Publisher__DevelopmentKey");
			Worker.Start();
			using CancellationTokenRegistration Stop = Limit.Token.Register(() =>
			{
				if (!Worker.HasExited)
				{
					Worker.Kill(true);
				}
			});
			Task<string> Output = Worker.StandardOutput.ReadToEndAsync(Limit.Token);
			Task<string> Errors = Worker.StandardError.ReadToEndAsync(Limit.Token);
			await Worker.StandardInput.WriteAsync(JsonSerializer.Serialize(Input).AsMemory(), Limit.Token);
			Worker.StandardInput.Close();
			await Worker.WaitForExitAsync(Limit.Token);
			string Result = await Output;
			await Errors;
			if (Worker.ExitCode != 0)
			{
				throw new McpException(Worker.ExitCode == 2 && Result.Length > 0
					? Result : "Development worker failed. Check local dependencies and saved progress.");
			}
			if (Action != "verify_publication")
				return Result;

			using JsonDocument Data = JsonDocument.Parse(Result);
			JsonElement Root = Data.RootElement;
			using AngleSharp.Html.Dom.IHtmlDocument Page = await new HtmlParser().ParseDocumentAsync(Root.GetProperty("Html").GetString()!, Limit.Token);
			string Content = Page.QuerySelector("main")?.TextContent ?? Page.Body?.TextContent ?? "";
			return JsonSerializer.Serialize(new
			{
				Status = Root.GetProperty("Status"),
				Title = Page.QuerySelector("h1")?.TextContent.Trim(),
				RawDirectives = Content.Contains("{{", StringComparison.Ordinal),
				InfoboxErrors = Page.QuerySelectorAll(".infobox-error").Length,
				CitationCount = Page.QuerySelectorAll(".citation-item").Length,
				CoverImages = Page.QuerySelectorAll(".cover-carousel img, .cover-grid img")
					.Select(x => x.GetAttribute("src")).ToArray(),
				GridLinks = Page.QuerySelectorAll(".cover-grid a[href]").Select(x => x.GetAttribute("href")).ToArray(),
				Images = Page.Images.Length,
				Blocks = Page.QuerySelectorAll("[class*=infobox],[class*=carousel],[class*=citation],[class*=cover-grid]")
					.Select(x => x.ClassName).Distinct().Take(30),
				Links = Page.QuerySelectorAll("a[href]").Select(x => x.GetAttribute("href")).Distinct().Take(150)
			});
		}
		finally
		{
			Serial.Release();
		}
	}
}
