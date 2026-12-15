using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WikiWikiWorld.Web.Configuration;

namespace WikiWikiWorld.Web.Services;

/// <summary>One account email, already localized, with a plain-text and an HTML body.</summary>
/// <param name="ToAddress">The recipient's address.</param>
/// <param name="FromName">The sender display name: the name of the site the person is using.</param>
/// <param name="Subject">The subject line.</param>
/// <param name="TextBody">The plain-text body.</param>
/// <param name="HtmlBody">The HTML body; every value in it must already be encoded.</param>
public sealed record class OutgoingEmail(string ToAddress, string FromName, string Subject, string TextBody, string HtmlBody);

/// <summary>
/// Delivers account emails as <see cref="EmailOptions.Delivery"/> says: as <c>.eml</c> files in development, or
/// through Postmark's HTTP API in production. One attempt only: a retried send could reach the person twice.
/// </summary>
/// <param name="Options">The email settings.</param>
/// <param name="HttpClientFactory">Creates the <see cref="ClientName"/> client for Postmark.</param>
/// <param name="DropFolderPath">The absolute folder <see cref="EmailDelivery.Files"/> writes to.</param>
/// <param name="Logger">Logs failed deliveries, without the message body.</param>
public sealed partial class TransactionalEmailService(
	IOptions<EmailOptions> Options,
	IHttpClientFactory HttpClientFactory,
	string DropFolderPath,
	ILogger<TransactionalEmailService> Logger)
{
	/// <summary>The name of the HTTP client used for Postmark.</summary>
	public const string ClientName = "Postmark";

	/// <summary>Postmark's single-message endpoint.</summary>
	private const string PostmarkEndpoint = "https://api.postmarkapp.com/email";

	/// <summary>Postmark's field names are PascalCase, unlike the web defaults <see cref="JsonContent"/> would use.</summary>
	private static readonly JsonSerializerOptions PostmarkJson = new();

	private readonly EmailOptions Settings = Options.Value;

	/// <summary>
	/// Delivers one message, sending it to <see cref="EmailOptions.RedirectAllTo"/> instead when that is set.
	/// </summary>
	/// <param name="Message">The message.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when the message was accepted for delivery or written to a file.</returns>
	public async Task<bool> SendAsync(OutgoingEmail Message, CancellationToken CancellationToken)
	{
		if (!string.IsNullOrWhiteSpace(Settings.RedirectAllTo))
		{
			Message = Message with { ToAddress = Settings.RedirectAllTo, Subject = $"[to {Message.ToAddress}] {Message.Subject}" };
		}

		try
		{
			return Settings.Delivery switch
			{
				EmailDelivery.Files => await WriteFileAsync(Message, CancellationToken),
				EmailDelivery.Postmark => await SendPostmarkAsync(Message, CancellationToken),
				null => throw new InvalidOperationException("Email:Delivery is not configured."),
				_ => throw new InvalidOperationException($"Unknown Email:Delivery {Settings.Delivery}."),
			};
		}
		catch (Exception Error) when (Error is HttpRequestException or IOException or SmtpException
			|| (Error is TaskCanceledException && !CancellationToken.IsCancellationRequested))
		{
			LogDeliveryFailed(Logger, Settings.Delivery?.ToString() ?? "none", Error.Message);
			return false;
		}
	}

	/// <summary>
	/// Writes the message to the drop folder as an <c>.eml</c> file, using the framework's pickup-directory
	/// writer so the MIME encoding is standard.
	/// </summary>
	/// <param name="Message">The message.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>Always <see langword="true"/>; a failure throws.</returns>
	private async Task<bool> WriteFileAsync(OutgoingEmail Message, CancellationToken CancellationToken)
	{
		Directory.CreateDirectory(DropFolderPath);
		using MailMessage Mail = new()
		{
			From = new MailAddress(Settings.FromAddress, Message.FromName, Encoding.UTF8),
			Subject = Message.Subject,
			SubjectEncoding = Encoding.UTF8,
			Body = Message.TextBody,
			BodyEncoding = Encoding.UTF8,
		};
		Mail.To.Add(Message.ToAddress);
		Mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(Message.HtmlBody, Encoding.UTF8, "text/html"));

		using SmtpClient Writer = new() { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = DropFolderPath };
		await Writer.SendMailAsync(Mail, CancellationToken);
		return true;
	}

	/// <summary>Sends the message through Postmark, with open and link tracking off.</summary>
	/// <param name="Message">The message.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when Postmark accepted the message.</returns>
	private async Task<bool> SendPostmarkAsync(OutgoingEmail Message, CancellationToken CancellationToken)
	{
		HttpClient Client = HttpClientFactory.CreateClient(ClientName);
		using HttpRequestMessage Request = new(HttpMethod.Post, PostmarkEndpoint)
		{
			Content = JsonContent.Create(new PostmarkMessage(
				From: new MailAddress(Settings.FromAddress, Message.FromName).ToString(),
				To: Message.ToAddress,
				Subject: Message.Subject,
				TextBody: Message.TextBody,
				HtmlBody: Message.HtmlBody), options: PostmarkJson),
		};
		Request.Headers.Add("Accept", "application/json");
		Request.Headers.Add("X-Postmark-Server-Token", Settings.ApiKey);

		using HttpResponseMessage Response = await Client.SendAsync(Request, CancellationToken);
		if (Response.IsSuccessStatusCode)
			return true;

		string Detail = await Response.Content.ReadAsStringAsync(CancellationToken);
		LogDeliveryFailed(Logger, "Postmark", $"{(int)Response.StatusCode}: {Detail[..Math.Min(Detail.Length, 300)]}");
		return false;
	}

	/// <summary>The body of a Postmark single-message request.</summary>
	/// <param name="From">The sender, with display name.</param>
	/// <param name="To">The recipient.</param>
	/// <param name="Subject">The subject line.</param>
	/// <param name="TextBody">The plain-text body.</param>
	/// <param name="HtmlBody">The HTML body.</param>
	private sealed record class PostmarkMessage(string From, string To, string Subject, string TextBody, string HtmlBody)
	{
		/// <summary>Gets the message stream: Postmark's default transactional stream.</summary>
		public string MessageStream { get; init; } = "outbound";

		/// <summary>Gets whether to track opens: never, for account emails.</summary>
		public bool TrackOpens { get; init; }

		/// <summary>Gets the link tracking mode: none, so links reach our site unchanged.</summary>
		public string TrackLinks { get; init; } = "None";
	}

	/// <summary>Logs a message that could not be delivered.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Delivery">The delivery method.</param>
	/// <param name="Reason">What went wrong.</param>
	[LoggerMessage(EventId = 7010, Level = LogLevel.Error, Message = "Account email not delivered by {Delivery}: {Reason}")]
	private static partial void LogDeliveryFailed(ILogger Logger, string Delivery, string Reason);
}
