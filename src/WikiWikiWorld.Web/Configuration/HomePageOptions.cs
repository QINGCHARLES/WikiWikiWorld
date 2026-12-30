namespace WikiWikiWorld.Web.Configuration;

/// <summary>The hand-picked parts of Magazedia's home page, kept per language edition.</summary>
/// <remarks>
/// The charts are typed in by hand until the site counts reads and downloads itself. An edition with no entry shows
/// none of these sections.
/// </remarks>
public sealed class HomePageOptions
{
	/// <summary>Configuration section bound at startup.</summary>
	public const string SectionName = "HomePage";

	/// <summary>Gets or sets each edition's picks, keyed by content culture such as <c>en</c>.</summary>
	public Dictionary<string, HomeEditionOptions> Editions { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];
}

/// <summary>One language edition's home page picks.</summary>
public sealed class HomeEditionOptions
{
	/// <summary>Gets or sets the year the charts cover, shown in their titles.</summary>
	public int ChartYear { get; set; }

	/// <summary>Gets or sets the slugs of the most read issues, in rank order.</summary>
	public string[] MostRead { get; set; } = [];

	/// <summary>Gets or sets the slugs of the most downloaded issues, in rank order.</summary>
	public string[] MostDownloaded { get; set; } = [];

	/// <summary>Gets or sets the slugs of charted issues whose covers show nudity; a plain "18+" tile replaces them.</summary>
	public string[] ExplicitCovers { get; set; } = [];

	/// <summary>Gets or sets the Monday (UTC) of the week in which the first of <see cref="EditorsPicks"/> shows.</summary>
	public DateOnly EditorsPicksStart { get; set; }

	/// <summary>Gets or sets the editor's picks, one a week in this order and then round again. An empty list hides the band.</summary>
	/// <remarks>Add new picks at the end, during the first time round, so that the week already showing does not change.</remarks>
	public HomeEditorsPickOptions[] EditorsPicks { get; set; } = [];

	/// <summary>Gets or sets the Talk topics shown in the carousel, in order. An empty list hides the carousel.</summary>
	public HomeConversationOptions[] Conversations { get; set; } = [];

	/// <summary>Gets or sets the run of issues with one missing, or <see langword="null"/> for no shelf.</summary>
	public HomeShelfOptions? Shelf { get; set; }
}

/// <summary>One issue the editors recommend, with their reason.</summary>
public sealed class HomeEditorsPickOptions
{
	/// <summary>Gets or sets the slug of the issue whose cover is shown.</summary>
	public string Issue { get; set; } = "";

	/// <summary>Gets or sets why it was picked, in two or three plain-text sentences in the edition's language.</summary>
	public string Reason { get; set; } = "";

	/// <summary>Gets or sets the slug of the article to read, such as the publication's. It can be the issue itself.</summary>
	public string ReadSlug { get; set; } = "";

	/// <summary>Gets or sets the words of the link to that article, in the edition's language.</summary>
	public string ReadLabel { get; set; } = "";

	/// <summary>Gets or sets a second publication to browse with this pick. Choose one with a single issue grid.</summary>
	public string RunSlug { get; set; } = "";

	/// <summary>Gets or sets the localised link text identifying the collection and its scope.</summary>
	public string RunLabel { get; set; } = "";
}

/// <summary>One Talk topic chosen for the home page, with the words to show large.</summary>
public sealed class HomeConversationOptions
{
	/// <summary>Gets or sets the ID of the topic (<c>ArticleTalkSubjects.Id</c>).</summary>
	public int SubjectId { get; set; }

	/// <summary>Gets or sets the excerpt of the opening post shown as the headline, in the member's own words.</summary>
	public string Quote { get; set; } = "";

	/// <summary>Gets or sets the ID of a reply to show beneath the headline, or <see langword="null"/> for none.</summary>
	public int? ReplyPostId { get; set; }

	/// <summary>Gets or sets the excerpt of that reply.</summary>
	public string? ReplyQuote { get; set; }
}

/// <summary>A run of consecutive issues with one that has no page yet.</summary>
public sealed class HomeShelfOptions
{
	/// <summary>Gets or sets the slugs of the issues before the gap, oldest first.</summary>
	public string[] Before { get; set; } = [];

	/// <summary>Gets or sets the slugs of the issues after the gap, oldest first.</summary>
	public string[] After { get; set; } = [];

	/// <summary>Gets or sets the missing issue's number.</summary>
	public string MissingNumber { get; set; } = "";

	/// <summary>Gets or sets the missing issue's cover date, as printed on the shelf.</summary>
	public string MissingDate { get; set; } = "";

	/// <summary>Gets or sets the start of the missing issue's slug. The shelf goes once a page with such a slug exists.</summary>
	public string MissingSlugPrefix { get; set; } = "";
}
