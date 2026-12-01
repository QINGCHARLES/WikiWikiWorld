namespace WikiWikiWorld.Web.Helpers;

/// <summary>
/// Turns the stored codes of the download lookup tables into English labels, which pages pass through <c>L[...]</c> to
/// translate. An unknown code is shown as stored, so a status added to the database later still appears.
/// </summary>
public static class DownloadLabels
{
	// l10n: "Received", "Verified", "Rejected", "Deployed", "Deploy error", "Unknown"
	// l10n: "Copyright holder", "Sharing permitted", "Public domain"
	// l10n: "Submitted", "Downloaded", "Being checked", "Accepted", "Posted"
	// l10n: "Public Domain (Copyright Expired or Waived)", "Creative Commons / Open License", "Permission from the Rightsholder", "Fair Use / Fair Dealing Exemption", "I am the Rightsholder / Creator"

	/// <summary>Gets the label key for a download status code (<c>DownloadUrlStatus.Status</c>).</summary>
	/// <param name="Code">The stored code, if any.</param>
	/// <returns>The English label, or the code itself when unknown; <see langword="null"/> for no status.</returns>
	public static string? Status(string? Code) => Code switch
	{
		null => null,
		"RECEIVED" => "Received",
		"VERIFIED" => "Verified",
		"REJECTED" => "Rejected",
		"DEPLOYED" => "Deployed",
		"DEPLOYERROR" => "Deploy error",
		"UNKNOWN" => "Unknown",
		_ => Code
	};

	/// <summary>Gets the label key for a copyright status code (<c>CopyrightStatus.Status</c>).</summary>
	/// <param name="Code">The stored code, if any.</param>
	/// <returns>The English label, or the code itself when unknown; <see langword="null"/> for no status.</returns>
	public static string? Copyright(string? Code) => Code switch
	{
		null => null,
		"COPYRIGHTHOLDER" => "Copyright holder",
		"SHAREPERMITTED" => "Sharing permitted",
		"PUBLICDOMAIN" => "Public domain",
		"UNKNOWN" => "Unknown",
		_ => Code
	};

	/// <summary>Gets the label key for an upload queue status code (<c>PublicationUploadQueueStatuses.Code</c>).</summary>
	/// <param name="Code">The stored code, if any.</param>
	/// <returns>The English label, or the code itself when unknown; <see langword="null"/> for none.</returns>
	public static string? QueueStatus(string? Code) => Code switch
	{
		null => null,
		"SUBMITTED" => "Submitted",
		"DOWNLOADED" => "Downloaded",
		"BEINGCHECKED" => "Being checked",
		"REJECTED" => "Rejected",
		"ACCEPTED" => "Accepted",
		"POSTED" => "Posted",
		_ => Code
	};

	/// <summary>
	/// Gets the label key for a copyright exemption a member chose (<c>PublicationUploadCopyrightExemptions.Code</c>), the
	/// same wording the upload form uses.
	/// </summary>
	/// <param name="Code">The stored code, if any.</param>
	/// <returns>The English label, or the code itself when unknown; <see langword="null"/> for none.</returns>
	public static string? Exemption(string? Code) => Code switch
	{
		null => null,
		"PUBLICDOMAIN" => "Public Domain (Copyright Expired or Waived)",
		"CREATIVECOMMONS" => "Creative Commons / Open License",
		"EXPLICITPERMISSION" => "Permission from the Rightsholder",
		"FAIRUSE" => "Fair Use / Fair Dealing Exemption",
		"OWNCONTENT" => "I am the Rightsholder / Creator",
		_ => Code
	};

	/// <summary>
	/// Renders plain text with its line breaks kept as <c>&lt;br&gt;</c>, HTML-encoded. Needed because the response
	/// prettifier collapses whitespace outside <c>pre</c>, <c>code</c> and <c>textarea</c>, so CSS <c>white-space</c> cannot.
	/// </summary>
	/// <param name="Text">The note or reason as entered.</param>
	/// <returns>The encoded text with a break between lines.</returns>
	public static Microsoft.AspNetCore.Html.IHtmlContent WithLineBreaks(string Text) =>
		new Microsoft.AspNetCore.Html.HtmlString(string.Join("<br />",
			Text.ReplaceLineEndings("\n").Split('\n').Select(System.Net.WebUtility.HtmlEncode)));

	/// <summary>Formats a size in bytes for administrators, with decimal units (1 MB = 1,000,000 bytes).</summary>
	/// <param name="SizeBytes">The size in bytes.</param>
	/// <returns>The size, such as <c>48.2 MB</c>.</returns>
	public static string Size(long SizeBytes) => SizeBytes switch
	{
		>= 1_000_000_000 => (SizeBytes / 1_000_000_000d).ToString("0.0", CultureInfo.CurrentCulture) + " GB",
		>= 1_000_000 => (SizeBytes / 1_000_000d).ToString("0.0", CultureInfo.CurrentCulture) + " MB",
		>= 1_000 => (SizeBytes / 1_000d).ToString("0.0", CultureInfo.CurrentCulture) + " KB",
		_ => SizeBytes.ToString("N0", CultureInfo.CurrentCulture) + " B"
	};
}
