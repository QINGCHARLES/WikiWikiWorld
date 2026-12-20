using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises the verification boundary without sending credentials to Cloudflare.</summary>
public sealed class TurnstileVerifierTests
{
	/// <summary>Both forms require an exact action and the specific configured request hostname.</summary>
	/// <param name="Action">Action returned by Siteverify.</param>
	/// <param name="Host">Hostname returned by Siteverify.</param>
	/// <param name="RequestHost">Host supplied by the protected handler.</param>
	/// <param name="Expected">Result for a signup attempt.</param>
	/// <returns>Completion after checking the signup result.</returns>
	[Theory]
	[InlineData("signup", "en.example.org", "en.example.org", TurnstileOutcome.Passed)]
	[InlineData("password_reset", "en.example.org", "en.example.org", TurnstileOutcome.Failed)]
	[InlineData(null, "en.example.org", "en.example.org", TurnstileOutcome.Failed)]
	[InlineData("signup", "ja.example.org", "en.example.org", TurnstileOutcome.Failed)]
	[InlineData("signup", "other.example.org", "other.example.org", TurnstileOutcome.Failed)]
	[InlineData("signup", "localhost", "localhost", TurnstileOutcome.Failed)]
	public async Task SignupChecksActionAndHost(string? Action, string Host, string RequestHost, TurnstileOutcome Expected)
	{
		using Stub Cloudflare = new(Action, Host);
		Assert.Equal(Expected, await Create(Cloudflare).VerifyAsync("sample", null, RequestHost, TurnstileOptions.SignupAction, default));
	}

	/// <summary>Missing or oversized tokens stay local. A replay is rejected by the simulated provider.</summary>
	/// <returns>Completion after checking both redemptions.</returns>
	[Fact]
	public async Task ResetRequiresFreshToken()
	{
		using Stub Cloudflare = new("password_reset", "en.example.org");
		TurnstileVerifier Verifier = Create(Cloudflare);
		foreach (string Token in new[] { "", new string('x', 2049) })
		{
			Assert.Equal(TurnstileOutcome.Failed, await Verifier.VerifyAsync(Token, null, "en.example.org", TurnstileOptions.ResetAction, default));
		}
		Assert.Equal(0, Cloudflare.Calls);
		Assert.Equal(TurnstileOutcome.Passed, await Verifier.VerifyAsync("sample", null, "en.example.org", TurnstileOptions.ResetAction, default));
		Assert.Equal(TurnstileOutcome.Failed, await Verifier.VerifyAsync("sample", null, "en.example.org", TurnstileOptions.ResetAction, default));
		Assert.Equal(2, Cloudflare.Calls);
	}

	/// <summary>Uses a configured allowlist and an isolated HTTP handler.</summary>
	/// <param name="Cloudflare">Simulated provider.</param>
	/// <returns>Verifier with production checks enabled.</returns>
	private static TurnstileVerifier Create(Stub Cloudflare) => new(
		Options.Create(new TurnstileOptions { SecretKey = "dummy" }),
		Options.Create(new SiteConfiguration { Sites = [new SiteInfo { Domains = ["en.example.org", "ja.example.org", "localhost"] }] }),
		Cloudflare, NullLogger<TurnstileVerifier>.Instance);

	/// <summary>Simulates a single-use response for the configured action and hostname.</summary>
	/// <param name="Action">Action returned in the response.</param>
	/// <param name="Host">Host returned in the response.</param>
	private sealed class Stub(string? Action, string Host) : HttpMessageHandler, IHttpClientFactory
	{
		internal int Calls;

		/// <inheritdoc/>
		public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

		/// <inheritdoc/>
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Assert.Equal(HttpMethod.Post, request.Method);
			Assert.Equal("https://challenges.cloudflare.com/turnstile/v0/siteverify", request.RequestUri?.AbsoluteUri);
			string Body = await request.Content!.ReadAsStringAsync(cancellationToken);
			Assert.Contains("response=sample", Body);
			Assert.Contains("secret=dummy", Body);
			return new(HttpStatusCode.OK)
			{
				Content = JsonContent.Create(new { success = ++Calls == 1, hostname = Host, action = Action }),
			};
		}
	}
}
