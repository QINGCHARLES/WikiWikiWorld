using Microsoft.AspNetCore.Authorization;

namespace WikiWikiWorld.Web.Pages.Profile;

/// <summary>Owner-only inbox and delivery controls for the current site and language.</summary>
/// <param name="Profiles">Resolves the named account and verifies the signed-in owner.</param>
/// <param name="Notifications">Queries visible replies and mentions and manages scoped receipts.</param>
/// <param name="Sites">Resolves host scope before handlers run.</param>
[Authorize]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class NotificationsModel(ProfileService Profiles, NotificationService Notifications,
	SiteResolverService Sites) : BasePageModel(Sites)
{
	/// <summary>Owner identity shared with the profile navigation.</summary>
	public ProfileHeader Header { get; private set; } = null!;

	/// <summary>Recipient scope derived exclusively from verified identity and request host.</summary>
	private InboxOwner Owner => new(Header.UserId, SiteId, Culture);

	/// <summary>Limits the page to items still awaiting acknowledgement.</summary>
	[BindProperty(SupportsGet = true)]
	public bool Unread { get; set; }

	/// <summary>Limits the inbox to direct mentions in Talk posts.</summary>
	[BindProperty(SupportsGet = true)]
	public bool Mentions { get; set; }

	/// <summary>Opens delivery preferences instead of loading the inbox.</summary>
	[BindProperty(SupportsGet = true)]
	public bool Settings { get; set; }

	/// <summary>Exclusive cursor for the next page of older activity.</summary>
	[BindProperty(SupportsGet = true)]
	public int? Before { get; set; }

	/// <summary>Keeps the original bulk acknowledgement boundary on older pages.</summary>
	[BindProperty(SupportsGet = true)]
	public int? Through { get; set; }

	/// <summary>Newest visible receipts at the selected cursor.</summary>
	public InboxPage Inbox { get; private set; } = new([], 0, false);

	/// <summary>Current reply delivery preference when settings are open.</summary>
	public bool RepliesEnabled { get; private set; }

	/// <summary>Current mention delivery preference when settings are open.</summary>
	public bool MentionsEnabled { get; private set; }

	/// <summary>Topics the owner can unmute even after hiding the original receipt.</summary>
	public IReadOnlyDictionary<int, string> MutedTopics { get; private set; } = new Dictionary<int, string>();

	/// <summary>Localized confirmation after an in-place operation or a normal form redirect.</summary>
	public string? NotificationNotice { get; private set; }

	/// <summary>Just-hidden receipt offered for undo, rechecked against the owner on submission.</summary>
	public int? UndoNotificationId { get; private set; }

	/// <summary>Canonical owner route with no view or cursor applied.</summary>
	public string InboxPath => $"/@{Uri.EscapeDataString(Header.UserName)}/notifications";

	/// <summary>Preserves the selected view on form submission and redirect.</summary>
	public string CurrentPath => Settings ? $"{InboxPath}?settings=true" : PagePath(Before, Through);

	/// <summary>Keeps the active filter and paging snapshot in local links and form redirects.</summary>
	/// <param name="Cursor">Exclusive upper ID, omitted on the newest page.</param>
	/// <param name="Cutoff">Snapshot carried onto older pages.</param>
	/// <returns>Inbox URL with lowercase parameter names.</returns>
	public string PagePath(int? Cursor, int? Cutoff)
	{
		List<string> Query = [];
		if (Unread)
		{
			Query.Add("unread=true");
		}
		if (Mentions)
		{
			Query.Add("mentions=true");
		}
		if (Cursor.HasValue && Cutoff.HasValue)
		{
			Query.Add($"before={Cursor}&through={Cutoff}");
		}
		return Query.Count == 0 ? InboxPath : $"{InboxPath}?{string.Join('&', Query)}";
	}

	/// <summary>Checks profile ownership before loading any personal activity or accepting changes.</summary>
	/// <param name="CancellationToken">Cancels the profile lookup.</param>
	/// <returns>A refusal for an unknown or foreign profile or invalid cursor, otherwise null.</returns>
	private async Task<IActionResult?> CheckOwnerAsync(CancellationToken CancellationToken)
	{
		AllowSearchEngineIndexingOfPage = false;
		Response.Headers.Vary = "Datastar-Request";
		if (!ModelState.IsValid || (Unread && Mentions) || Before is <= 0 || Through is <= 0 || Before.HasValue != Through.HasValue)
			return BadRequest();
		if (RouteData.Values["Username"] is not string Username)
			return NotFound();

		ProfileHeader? Profile = await Profiles.GetHeaderAsync(Username, User, SiteId, CancellationToken);
		if (Profile is null)
			return NotFound();
		if (!Profile.IsOwner)
			return Forbid();

		Header = Profile;
		return null;
	}

	/// <summary>Loads delivery preferences or filtered receipts without changing read state.</summary>
	/// <param name="CancellationToken">Cancels database queries.</param>
	/// <returns>Completion after loading only the active view.</returns>
	private async Task LoadAsync(CancellationToken CancellationToken)
	{
		if (Settings)
		{
			RepliesEnabled = await Notifications.IsEnabledAsync(Owner, NotificationService.Reply, CancellationToken);
			MentionsEnabled = await Notifications.IsEnabledAsync(Owner, NotificationService.Mention, CancellationToken);
			MutedTopics = await Notifications.MutedTopicsAsync(Owner, CancellationToken);
		}
		else
		{
			Inbox = await Notifications.LoadAsync(Owner, Unread, Mentions, Before, Through, CancellationToken);
		}
	}

	/// <summary>Displays the owner's notifications or delivery settings.</summary>
	/// <param name="CancellationToken">Cancels profile and inbox reads.</param>
	/// <returns>The requested private page or an access failure.</returns>
	public async Task<IActionResult> OnGetAsync(CancellationToken CancellationToken)
	{
		if (await CheckOwnerAsync(CancellationToken) is { } Failure)
			return Failure;

		NotificationNotice = TempData[nameof(NotificationNotice)] as string;
		UndoNotificationId = TempData[nameof(UndoNotificationId)] as int?;
		await LoadAsync(CancellationToken);
		return Page();
	}

	/// <summary>Updates inbox items or independent reply and mention preferences, refreshing the active view.</summary>
	/// <param name="Operation">Action selected by the submitted button.</param>
	/// <param name="Id">Receipt, topic or bulk cutoff for the chosen operation.</param>
	/// <param name="CancellationToken">Cancels the operation and any subsequent refresh.</param>
	/// <returns>A local redirect, refreshed inbox and account menu, or refusal.</returns>
	public async Task<IActionResult> OnPostAsync([FromQuery] string Operation, [FromQuery] int Id, CancellationToken CancellationToken)
	{
		if (await CheckOwnerAsync(CancellationToken) is { } Failure)
			return Failure;

		switch (Operation)
		{
			case "open":
				string? Path = await Notifications.OpenAsync(Owner, Id, CancellationToken);
				if (Path is not null)
					return LocalRedirect(Path);
				NotificationNotice = SharedResource.Text("This item is no longer available.");
				break;
			case "read":
			case "unread":
			case "readall" when Id > 0:
				await Notifications.SetReadAsync(Owner, Id, Operation != "unread", Operation == "readall", CancellationToken);
				if (Operation == "readall")
				{
					NotificationNotice = SharedResource.Text("Marked all notifications in this edition as read.");
				}
				break;
			case "hide":
			case "undo":
				if (await Notifications.SetHiddenAsync(Owner, Id, Operation == "hide", CancellationToken) && Operation == "hide")
				{
					NotificationNotice = SharedResource.Text("Notification hidden.");
					UndoNotificationId = Id;
				}
				break;
			case "mute":
				NotificationNotice = await Notifications.MuteAsync(Owner, Id, CancellationToken)
					? SharedResource.Text("Thread muted.") : SharedResource.Text("This item is no longer available.");
				break;
			case "unmute":
				await Notifications.UnmuteAsync(Owner, Id, CancellationToken);
				NotificationNotice = SharedResource.Text("Thread unmuted.");
				break;
			case "enable":
			case "disable":
			case "enablementions":
			case "disablementions":
				string Kind = Operation is "enablementions" or "disablementions" ? NotificationService.Mention : NotificationService.Reply;
				await Notifications.SetEnabledAsync(Owner, Kind, Operation is "enable" or "enablementions", CancellationToken);
				NotificationNotice = SharedResource.Text("Notification settings saved.");
				break;
			default:
				return BadRequest();
		}

		if (Request.Headers["Datastar-Request"] != "true")
		{
			TempData[nameof(NotificationNotice)] = NotificationNotice;
			TempData[nameof(UndoNotificationId)] = UndoNotificationId;
			return LocalRedirect(CurrentPath);
		}

		await LoadAsync(CancellationToken);
		return Partial("_NotificationUpdate", this);
	}
}
