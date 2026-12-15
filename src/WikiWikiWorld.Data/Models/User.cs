using Microsoft.AspNetCore.Identity;

namespace WikiWikiWorld.Data.Models;

/// <summary>
/// Represents a user in the application.
/// </summary>
public sealed class User : IdentityUser<Guid>
{
	/// <summary>
	/// Gets or sets whether an administrator has suspended the account's access.
	/// </summary>
	public bool IsDisabled { get; set; }

    /// <summary>
    /// Gets or sets the GUID of the user's profile picture.
    /// </summary>
    public Guid? ProfilePicGuid { get; set; }

    /// <summary>
    /// Gets or sets the date and time when this user was created.
    /// </summary>
    public DateTimeOffset DateCreated { get; set; }

    /// <summary>
    /// Gets or sets the date and time when this user was deleted, if applicable.
    /// </summary>
    public DateTimeOffset? DateDeleted { get; set; }

	/// <summary>
	/// Gets or sets when the account passed the one-off captcha, or <see langword="null"/> if it never has.
	/// Accounts created before verification existed were marked at that release.
	/// </summary>
	public DateTimeOffset? DateHumanChecked { get; set; }
}
