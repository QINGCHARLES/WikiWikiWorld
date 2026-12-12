using System.Text;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Compares the direct UTF-8 path and the response actually sent by middleware with the DOM reference.</summary>
public sealed class TokenFormatterTests
{
	/// <summary>Requires real fast-path use and exact bytes, including significant inline spaces and escaped data.</summary>
	/// <param name="Body">Markup within the full page.</param>
	/// <returns>Completion after reference serialization and middleware execution.</returns>
	[Theory]
	[InlineData("<p>  a\t  b &amp; c\u00a0日本語 😁 <em> hello </em> </p>")]
	[InlineData("<ol><li>Title. <em>Journal</em> <div>Referenced by</div></li></ol>")]
	[InlineData("<li><a href='/'>CURA.</a> CURA.<div>Referenced by</div></li>")]
	[InlineData("<ul><li>Intro <ul><li>nested</li></ul> trailing text</li></ul>")]
	[InlineData("<blockquote><p> </p></blockquote><div data-foo='' data-bar='A&amp;B'></div>")]
	[InlineData("<pre>\n  a  b\n&lt;x&gt;</pre><textarea>\n &amp;&lt;/textarea&gt;</textarea><code>a   b</code>")]
	[InlineData("<script> const x = '<p> &amp;'; </script><style> p > span { display: none } </style>")]
	[InlineData("<p data-test='&quot; onclick=&quot;x'>&lt;img src=x onerror=alert(1)&gt;</p>")]
	[InlineData("<div><!-- Header --><button disabled><svg viewBox='0 0 24 24'><path pathLength='1'/></svg> Save</button></div>")]
	[InlineData("<span><svg data-when-public='true' version='1.1' aria-hidden='true'><use href='/icons.svg#Public'></use></svg></span>")]
	[InlineData("<table><tbody><tr><td>A</td><td></td></tr></tbody></table>")]
	[InlineData("<P CLASS='A' data-flag='' title='&lt;&gt;&quot;&amp;'>Title</P>")]
	[InlineData("<p>Español &amp; عربي &#x1F600; &lt;script&gt;alert(1)&lt;/script&gt;</p>")]
	[InlineData("<p>line 1<br/>line 2</p><img alt='&quot; onerror=&quot;no' src='/photo.jpg'>")]
	public async Task MatchesReference(string Body)
	{
		string Html = Page(Body);
		byte[] Expected = Encoding.UTF8.GetBytes(await HtmlPrettifyMiddleware.PrettifyHtmlAsync(Html, default));
		Assert.True(TokenFormatter.TryFormat(Html, default, out ReadOnlyMemory<byte> Result));
		Assert.Equal(Expected, Result.ToArray());
		Assert.Equal(Expected, await SendAsync(Html, Encoding.UTF8));
	}

	/// <summary>Requires fallback to start over with the original input even after most of a page has been written.</summary>
	/// <param name="Body">Markup requiring DOM handling.</param>
	/// <returns>Completion after the middleware has emitted exactly one complete document.</returns>
	[Theory]
	[InlineData("<table><tr><td>implicit tbody</td></tr></table>")]
	[InlineData("<div contenteditable='true'><p> keep   this </p></div>")]
	[InlineData("<div style='white-space: pre-wrap'>  a    b</div>")]
	[InlineData("<svg><linearGradient id='a'><stop offset='0'/></linearGradient></svg>")]
	[InlineData("<template><p> a   b </p></template>")]
	[InlineData("<p><blockquote>invalid nesting</blockquote></p>")]
	[InlineData("<p><em>mismatched</p></em>")]
	[InlineData("<div data-x='1'data-y='2'></div>")]
	[InlineData("<pre><code> a   b </code></pre>")]
	[InlineData("<p>a<!-- hello --> b</p>")]
	[InlineData("<math><mi>x</mi></math>")]
	[InlineData("<svg viewBox='0 0 24 24' preserveAspectRatio='none'></svg>")]
	[InlineData("<noscript><p>Enable JavaScript</p></noscript>")]
	[InlineData("<input id='a' id='b'>")]
	public async Task DefersToDom(string Body)
	{
		string Html = Page("<p>Before</p>" + Body + "<p>After</p>");
		Assert.False(TokenFormatter.TryFormat(Html, default, out ReadOnlyMemory<byte> Result));
		Assert.True(Result.IsEmpty);
		Assert.Equal(Encoding.UTF8.GetBytes(await HtmlPrettifyMiddleware.PrettifyHtmlAsync(Html, default)),
			await SendAsync(Html, Encoding.UTF8));
	}

	/// <summary>Checks that non-UTF-8 pages retain their declared encoding and HTML fragments still receive DOM wrappers.</summary>
	/// <returns>Completion after both responses are verified.</returns>
	[Fact]
	public async Task PreservesOtherEncodingsAndIncompleteDocuments()
	{
		string Html = Page("<p>café</p>");
		Assert.Equal(Encoding.Latin1.GetBytes(await HtmlPrettifyMiddleware.PrettifyHtmlAsync(Html, default)),
			await SendAsync(Html, Encoding.Latin1));
		const string Fragment = "<p>Hi</p>";
		Assert.False(TokenFormatter.TryFormat(Fragment, default, out _));
		Assert.Equal(Encoding.UTF8.GetBytes(await HtmlPrettifyMiddleware.PrettifyHtmlAsync(Fragment, default)),
			await SendAsync(Fragment, Encoding.UTF8));
	}

	/// <summary>A cancelled request must stop tokenization without retrying the same work in the DOM.</summary>
	[Fact]
	public void PropagatesCancellation()
	{
		using CancellationTokenSource Source = new();
		Source.Cancel();
		Assert.Throws<OperationCanceledException>(() => TokenFormatter.TryFormat(Page("Hello"), Source.Token, out _));
	}

	/// <summary>Wraps each case with the explicit boundaries emitted by Razor.</summary>
	/// <param name="Body">Markup being tested.</param>
	/// <returns>A complete page with encoded title text.</returns>
	private static string Page(string Body) =>
		$"<!doctype html><html lang='en'><head><title>Demo &amp; Test</title></head><body>{Body}</body></html>";

	/// <summary>Exercises the response stream replacement, charset selection and content length handling.</summary>
	/// <param name="Html">Input before formatting.</param>
	/// <param name="Charset">Encoding advertised by the page.</param>
	/// <returns>Exact bytes delivered to the original stream.</returns>
	private static async Task<byte[]> SendAsync(string Html, Encoding Charset)
	{
		using MemoryStream Stream = new();
		DefaultHttpContext Context = new();
		Context.Response.Body = Stream;
		HtmlPrettifyMiddleware Middleware = new(async Request =>
		{
			Request.Response.ContentType = $"text/html; charset={Charset.WebName}";
			Request.Response.ContentLength = Charset.GetByteCount(Html);
			await Request.Response.Body.WriteAsync(Charset.GetBytes(Html), Request.RequestAborted);
		});
		await Middleware.Invoke(Context);
		Assert.Same(Stream, Context.Response.Body);
		Assert.Null(Context.Response.ContentLength);
		return Stream.ToArray();
	}
}
