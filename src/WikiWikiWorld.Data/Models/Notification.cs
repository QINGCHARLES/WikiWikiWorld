namespace WikiWikiWorld.Data.Models;

/// <summary>Private receipt for one Talk post. Content stays on the original post.</summary>
public sealed class Notification
{
	/// <summary>Monotonic inbox cursor and upper bound for bulk reads.</summary>
	public int Id { get; init; }
	/// <summary>Account whose private inbox this row belongs to.</summary>
	public required Guid RecipientUserId { get; init; }
	/// <summary>Site on which the discussion took place.</summary>
	public required int SiteId { get; init; }
	/// <summary>Language edition of the discussion's article.</summary>
	public required string Culture { get; init; }
	/// <summary>Stable activity name shared with the delivery preference.</summary>
	public required string Kind { get; init; }
	/// <summary>Identifies the new reply even after the article is renamed.</summary>
	public int PostId { get; init; }
	/// <summary>Lets EF insert the reply and receipt in one save before the post has an ID.</summary>
	public required ArticleTalkSubjectPost Post { get; init; }
	/// <summary>UTC posting instant used for the activity label.</summary>
	public required DateTimeOffset DateCreated { get; init; }
	/// <summary>Last acknowledgement in UTC, cleared when marked unread.</summary>
	public DateTimeOffset? DateRead { get; set; }
	/// <summary>When hidden in UTC. Undo clears only this field.</summary>
	public DateTimeOffset? DateHidden { get; set; }
}

/// <summary>Owner override for future deliveries of one activity kind in an edition.</summary>
public sealed class NotificationPreference
{
	/// <summary>Account whose private inbox this row belongs to.</summary>
	public required Guid RecipientUserId { get; init; }
	/// <summary>Site on which the discussion took place.</summary>
	public required int SiteId { get; init; }
	/// <summary>Language edition of the discussion's article.</summary>
	public required string Culture { get; init; }
	/// <summary>Stable activity name shared with the delivery preference.</summary>
	public required string Kind { get; init; }
	/// <summary>Whether new alerts of this kind may enter the inbox.</summary>
	public required bool Enabled { get; set; }
}

/// <summary>Stops new alerts from one discussion while preserving existing inbox entries.</summary>
public sealed class MutedTalkSubject
{
	/// <summary>Account whose private inbox this row belongs to.</summary>
	public required Guid RecipientUserId { get; init; }
	/// <summary>Site on which the discussion took place.</summary>
	public required int SiteId { get; init; }
	/// <summary>Language edition of the discussion's article.</summary>
	public required string Culture { get; init; }
	/// <summary>Topic to silence, independent of its current slug.</summary>
	public required int SubjectId { get; init; }
}
