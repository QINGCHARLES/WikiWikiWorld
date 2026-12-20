using System.Net.Http.Json;
using System.Net.Mail;
using System.Net.Http.Headers;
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
/// through Zoho CPaaS's HTTP API in production. One attempt only: a retried send could reach the person twice.
/// </summary>
/// <param name="Options">The email settings.</param>
/// <param name="HttpClientFactory">Creates the <see cref="ClientName"/> client for Zoho.</param>
/// <param name="DropFolderPath">The absolute folder <see cref="EmailDelivery.Files"/> writes to.</param>
/// <param name="Logger">Logs failed deliveries, without the message body.</param>
public sealed partial class TransactionalEmailService(
	IOptions<EmailOptions> Options,
	IHttpClientFactory HttpClientFactory,
	string DropFolderPath,
	ILogger<TransactionalEmailService> Logger)
{
	/// <summary>The name of the HTTP client used for Zoho.</summary>
	public const string ClientName = "Zoho";

	private readonly EmailOptions Settings = Options.Value;

	/// <summary>
	/// Delivers one message, sending it to <see cref="EmailOptions.RedirectAllTo"/> instead when that is set.
	/// </summary>
	/// <param name="Site">The sending site.</param>
	/// <param name="Message">The message.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when the message was accepted for delivery or written to a file.</returns>
	public async Task<bool> SendAsync(EmailSite Site, OutgoingEmail Message, CancellationToken CancellationToken)
	{
		if (!string.IsNullOrWhiteSpace(Settings.RedirectAllTo))
		{
			Message = Message with { ToAddress = Settings.RedirectAllTo, Subject = $"[to {Message.ToAddress}] {Message.Subject}" };
		}

		try
		{
			return Settings.Delivery switch
			{
				EmailDelivery.Files => await WriteFileAsync(Site, Message, CancellationToken),
				EmailDelivery.Zoho => await SendZohoAsync(Site, Message, CancellationToken),
				null => throw new InvalidOperationException("Email:Delivery is not configured."),
				_ => throw new InvalidOperationException($"Unknown Email:Delivery {Settings.Delivery}."),
			};
		}
		catch (Exception Error) when (Error is HttpRequestException or IOException or SmtpException or FormatException or UnauthorizedAccessException
			|| (Error is TaskCanceledException && !CancellationToken.IsCancellationRequested))
		{
			LogDeliveryFailed(Logger, Settings.Delivery?.ToString() ?? "none", Error.GetType().Name);
			return false;
		}
	}

	/// <summary>
	/// Writes the message to the drop folder as an <c>.eml</c> file, using the framework's pickup-directory
	/// writer so the MIME encoding is standard.
	/// </summary>
	/// <param name="Site">The sending site.</param>
	/// <param name="Message">The message.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns>Always <see langword="true"/>; a failure throws.</returns>
	private async Task<bool> WriteFileAsync(EmailSite Site, OutgoingEmail Message, CancellationToken CancellationToken)
	{
		Directory.CreateDirectory(DropFolderPath);
		using MailMessage Mail = new()
		{
			From = new MailAddress(Site.FromAddress, Message.FromName, Encoding.UTF8),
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

	/// <summary>Sends the message through Zoho, with open and link tracking off.</summary>
	/// <param name="Site">The sending site.</param>
	/// <param name="Message">The message.</param>
	/// <param name="CancellationToken">The cancellation token.</param>
	/// <returns><see langword="true"/> when Zoho accepted the message.</returns>
	private async Task<bool> SendZohoAsync(EmailSite Site, OutgoingEmail Message, CancellationToken CancellationToken)
	{
		using HttpClient Client = HttpClientFactory.CreateClient(ClientName);
		using HttpRequestMessage Request = new(HttpMethod.Post, "https://cpaas.zoho.com/v1.1/email")
		{
			Content = JsonContent.Create(new
			{
				from = new { address = Site.FromAddress, name = Message.FromName },
				to = new[] { new { email_address = new { address = Message.ToAddress } } },
				subject = Message.Subject,
				htmlbody = Message.HtmlBody,
				textbody = Message.TextBody,
				track_opens = false,
				track_clicks = false,
			}),
		};
		Request.Headers.Authorization = new AuthenticationHeaderValue(EmailSite.Scheme, Site.Key);
		Request.Headers.Accept.ParseAdd("application/json");

		using HttpResponseMessage Response = await Client.SendAsync(Request, CancellationToken);
		if (Response.IsSuccessStatusCode)
			return true;

		// Provider errors can echo message content or authorization details.
		LogDeliveryFailed(Logger, ClientName, $"HTTP {(int)Response.StatusCode}");
		return false;
	}

	/// <summary>Logs a message that could not be delivered.</summary>
	/// <param name="Logger">The logger.</param>
	/// <param name="Delivery">The delivery method.</param>
	/// <param name="Reason">What went wrong.</param>
	[LoggerMessage(EventId = 7010, Level = LogLevel.Error, Message = "Account email not delivered by {Delivery}: {Reason}")]
	private static partial void LogDeliveryFailed(ILogger Logger, string Delivery, string Reason);
}
