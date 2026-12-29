using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data.Models;

namespace WikiWikiWorld.Data;

/// <summary>
/// The database context for the WikiWikiWorld application.
/// </summary>
public class WikiWikiWorldDbContext : IdentityDbContext<User, Role, Guid>
{
	/// <summary>
	/// Filter name for soft delete filtering.
	/// </summary>
	public const string SoftDeleteFilter = nameof(SoftDeleteFilter);

	/// <summary>
	/// The body of <c>CK_DownloadUrls_LinkCheck</c>, as in <c>Create.sql</c>: a download's link is never seen online without
	/// a check, nor later than its last check.
	/// </summary>
	public const string LinkCheckConstraintSql = "DateLinkOnline IS NULL OR (DateLinkChecked IS NOT NULL AND DateLinkOnline <= DateLinkChecked)";

	/// <summary>
	/// Filter name for multi-tenant site filtering.
	/// </summary>
	public const string SiteFilter = nameof(SiteFilter);

	/// <summary>
	/// Filter name for culture filtering.
	/// </summary>
	public const string CultureFilter = nameof(CultureFilter);

	private readonly int? _currentSiteId;
	private readonly string? _currentCulture;
	private readonly bool _allowCrossSiteAndCultureQueries;

	/// <summary>
	/// Initializes a new instance of the <see cref="WikiWikiWorldDbContext"/> class.
	/// </summary>
	/// <param name="Options">The options for this context.</param>
	/// <remarks>Used for migrations and design-time scenarios.</remarks>
	public WikiWikiWorldDbContext(DbContextOptions<WikiWikiWorldDbContext> Options) : base(Options)
	{
		_allowCrossSiteAndCultureQueries = true;
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="WikiWikiWorldDbContext"/> class with site context.
	/// </summary>
	/// <param name="Options">The options for this context.</param>
	/// <param name="SiteContext">The site context service for multi-tenant filtering.</param>
	public WikiWikiWorldDbContext(DbContextOptions<WikiWikiWorldDbContext> Options, ISiteContextService SiteContext) : base(Options)
	{
		_allowCrossSiteAndCultureQueries = SiteContext.AllowCrossSiteAndCultureQueries;
		_currentSiteId = SiteContext.GetCurrentSiteId();
		_currentCulture = SiteContext.GetCurrentCulture();

		if (!_allowCrossSiteAndCultureQueries)
		{
			if (_currentSiteId is null)
			{
				throw new InvalidOperationException("Site ID is required unless cross-site and cross-culture queries are explicitly allowed.");
			}

			if (string.IsNullOrWhiteSpace(_currentCulture))
			{
				throw new InvalidOperationException("Culture is required unless cross-site and cross-culture queries are explicitly allowed.");
			}
		}
	}

	/// <summary>
	/// Gets or sets the article revisions.
	/// </summary>
	public DbSet<ArticleRevision> ArticleRevisions { get; set; } = null!;

	/// <summary>
	/// Gets the visible revisions in the request's site and language. Start every lookup by URL slug here, not from
	/// <see cref="ArticleRevisions"/>.
	/// </summary>
	/// <remarks>
	/// Results match <see cref="ArticleRevisions"/>, whose global filters already apply the same scope. Those filters are
	/// conditional (<c>@allow OR SiteId = @site</c>), so SQLite can't seek with them and reads every article instead.
	/// The direct equalities here let it use the site, culture and slug indexes. Contexts that allow cross-site
	/// queries stay unrestricted.
	/// </remarks>
	public IQueryable<ArticleRevision> EditionArticles
	{
		get
		{
			if (_allowCrossSiteAndCultureQueries)
				return ArticleRevisions;

			int SiteId = _currentSiteId!.Value;
			string Culture = _currentCulture!;
			return ArticleRevisions.Where(r => r.SiteId == SiteId && r.Culture == Culture);
		}
	}

	/// <summary>
	/// Gets or sets revision memberships; join filtered article revisions to enforce visibility and site/culture scope.
	/// </summary>
	public DbSet<ArticleCategoryMembership> ArticleCategoryMemberships { get; set; } = null!;

	/// <summary>
	/// Gets or sets what current revisions point at; join filtered article revisions to enforce site and language scope.
	/// </summary>
	public DbSet<ArticleReference> ArticleReferences { get; set; } = null!;

	/// <summary>
	/// Gets or sets the file revisions.
	/// </summary>
	public DbSet<FileRevision> FileRevisions { get; set; } = null!;

	/// <summary>
	/// Gets or sets the article culture links.
	/// </summary>
	public DbSet<ArticleCultureLink> ArticleCultureLinks { get; set; } = null!;

	/// <summary>Gets the locks that limit editing of articles in the current edition to chosen roles.</summary>
	public DbSet<ArticleLock> ArticleLocks => Set<ArticleLock>();

	/// <summary>
	/// Gets or sets the download URLs.
	/// </summary>
	public DbSet<DownloadUrl> DownloadUrls { get; set; } = null!;

	/// <summary>
	/// Gets or sets the copyright statuses.
	/// </summary>
	public DbSet<CopyrightStatus> CopyrightStatuses { get; set; } = null!;

	/// <summary>
	/// Gets or sets the download URL statuses.
	/// </summary>
	public DbSet<DownloadUrlStatus> DownloadUrlStatuses { get; set; } = null!;

	/// <summary>
	/// Gets or sets the download URL notes.
	/// </summary>
	public DbSet<DownloadUrlNote> DownloadUrlNotes { get; set; } = null!;

	/// <summary>
	/// Gets or sets the article talk subjects.
	/// </summary>
	public DbSet<ArticleTalkSubject> ArticleTalkSubjects { get; set; } = null!;

	/// <summary>
	/// Gets or sets the article talk subject posts.
	/// </summary>
	public DbSet<ArticleTalkSubjectPost> ArticleTalkSubjectPosts { get; set; } = null!;

	/// <summary>Private activity receipts for the current edition.</summary>
	public DbSet<Notification> Notifications => Set<Notification>();

	/// <summary>Per-recipient delivery overrides in the current edition.</summary>
	public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

	/// <summary>Topics excluded from future delivery in this edition.</summary>
	public DbSet<MutedTalkSubject> MutedTalkSubjects => Set<MutedTalkSubject>();

	/// <summary>Gets private conversations; callers must additionally enforce participant membership.</summary>
	public DbSet<PrivateConversation> PrivateConversations { get; set; } = null!;

	/// <summary>Gets the explicit account memberships that grant conversation access.</summary>
	public DbSet<PrivateConversationParticipant> PrivateConversationParticipants { get; set; } = null!;

	/// <summary>Gets private message bodies; only participant-authorized services may expose them.</summary>
	public DbSet<PrivateMessage> PrivateMessages { get; set; } = null!;

	/// <summary>
	/// Gets or sets the bookmark lists.
	/// </summary>
	public DbSet<BookmarkList> BookmarkLists { get; set; } = null!;

	/// <summary>
	/// Gets or sets the bookmarks.
	/// </summary>
	public DbSet<Bookmark> Bookmarks { get; set; } = null!;

	/// <summary>
	/// Gets or sets the publication upload copyright exemptions.
	/// </summary>
	public DbSet<PublicationUploadCopyrightExemption> PublicationUploadCopyrightExemptions { get; set; } = null!;

	/// <summary>
	/// Gets or sets the publication upload queue statuses.
	/// </summary>
	public DbSet<PublicationUploadQueueStatus> PublicationUploadQueueStatuses { get; set; } = null!;

	/// <summary>
	/// Gets or sets the publication upload queue.
	/// </summary>
	public DbSet<PublicationUploadQueue> PublicationUploadQueue { get; set; } = null!;

	/// <summary>
	/// Gets or sets the article domain redirects.
	/// </summary>
	public DbSet<ArticleDomainRedirect> ArticleDomainRedirects { get; set; } = null!;

	/// <summary>
	/// Gets or sets the trusted-link-domain proposals and decisions. Global: not filtered by site or culture.
	/// </summary>
	public DbSet<TrustedLinkDomain> TrustedLinkDomains { get; set; } = null!;

	/// <summary>
	/// Gets or sets the verification and password-reset emails sent to accounts. Global: accounts are shared by every site.
	/// </summary>
	public DbSet<EmailVerification> EmailVerifications { get; set; } = null!;

	/// <inheritdoc/>
	protected override void OnModelCreating(ModelBuilder Builder)
	{
		base.OnModelCreating(Builder);

		Builder.Entity<User>(b =>
		{
			b.ToTable("Users");
			b.HasQueryFilter(SoftDeleteFilter, u => u.DateDeleted == null);
			b.Property(u => u.IsDisabled).HasDefaultValue(false);
		});

		Builder.Entity<Role>(b =>
		{
			b.ToTable("Roles");
			b.HasQueryFilter(SoftDeleteFilter, r => r.DateDeleted == null);
		});

		Builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>>(b =>
		{
			b.ToTable("UserRoles");
		});

		Builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>(b =>
		{
			b.ToTable("UserClaims");
		});

		Builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>(b =>
		{
			b.ToTable("UserLogins");
		});

		Builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>>(b =>
		{
			b.ToTable("RoleClaims");
		});

		Builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>(b =>
		{
			b.ToTable("UserTokens");
		});

		Builder.Entity<ArticleRevision>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
			b.HasIndex(e => new { e.SiteId, e.Culture, e.UrlSlug, e.DateCreated });
			b.HasIndex(e => new { e.CanonicalArticleId, e.SiteId, e.Culture }, "IX_ArticleRevisions_CurrentByCanonicalId")
				.HasFilter("IsCurrent AND DateDeleted IS NULL");
			b.HasIndex(e => new { e.CanonicalArticleId, e.CreatedByUserId, e.DateCreated }, "IX_ArticleRevisions_ArticleContributors")
				.HasFilter("DateDeleted IS NULL");
			b.HasIndex(e => new { e.SiteId, e.Culture, e.UrlSlug, e.IsCurrent }).HasFilter("IsCurrent = 1 AND DateDeleted IS NULL");
			b.HasIndex(e => new { e.SiteId, e.Culture, e.Type, e.Title, e.Id, e.UrlSlug, e.DisplayTitle }, "IX_ArticleRevisions_Sitemap_Html")
				.HasFilter("IsCurrent AND DateDeleted IS NULL");
			b.HasIndex(e => new { e.SiteId, e.Culture, e.Type, e.Id, e.UrlSlug, e.DateCreated }, "IX_ArticleRevisions_Sitemap_Xml")
				.HasFilter("IsCurrent AND DateDeleted IS NULL");
		});

		Builder.Entity<ArticleCategoryMembership>(b =>
		{
			b.ToTable("ArticleCategoryMemberships");
			b.HasKey(e => new { e.ArticleRevisionId, e.CategorySlug });
			b.Property(e => e.CategorySlug).IsRequired();
			b.HasIndex(e => new { e.CategorySlug, e.ArticleRevisionId });
			b.HasOne<ArticleRevision>().WithMany(e => e.CategoryMemberships)
				.HasForeignKey(e => e.ArticleRevisionId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		Builder.Entity<ArticleReference>(b =>
		{
			b.ToTable("ArticleReferences");
			b.HasKey(e => new { e.ArticleRevisionId, e.TargetSlug, e.Kind });
			b.HasIndex(e => new { e.TargetSlug, e.Kind, e.ArticleRevisionId });
			b.HasOne<ArticleRevision>().WithMany(e => e.References)
				.HasForeignKey(e => e.ArticleRevisionId)
				.OnDelete(DeleteBehavior.Cascade);
		});

		Builder.Entity<FileRevision>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasIndex(e => e.StagingUploadId, "UX_FileRevisions_StagingUploadId")
				.IsUnique().HasFilter("StagingUploadId IS NOT NULL");
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasIndex(e => new { e.CanonicalFileId, e.DateCreated });
		});

		Builder.Entity<ArticleCultureLink>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasIndex(e => new { e.SiteId, e.CanonicalArticleId });
			b.HasIndex(e => e.ArticleCultureLinkGroupId, "IX_ArticleCultureLinks_GroupId_Active")
				.HasFilter("DateDeleted IS NULL");
			// An article belongs to at most one active language group.
			b.HasIndex(e => new { e.SiteId, e.CanonicalArticleId }, "UX_ArticleCultureLinks_SiteId_CanonicalArticleId_Active")
				.IsUnique()
				.HasFilter("DateDeleted IS NULL");
		});

		Builder.Entity<ArticleLock>(b =>
		{
			b.HasKey(e => new { e.SiteId, e.Culture, e.CanonicalArticleId });
			b.HasOne<User>().WithMany().HasForeignKey(e => e.LockedByUserId).OnDelete(DeleteBehavior.SetNull);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
		});

		Builder.Entity<DownloadUrl>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasIndex(e => new { e.SiteId, e.HashSha256 });
			// One active record per file hash on a site, so {{DownloadsBox <hash>}} is unambiguous. Deleted records may repeat it.
			b.HasIndex(e => new { e.SiteId, e.HashSha256 }, "UX_DownloadUrls_SiteId_HashSha256_Active")
				.IsUnique()
				.HasFilter("DateDeleted IS NULL");
			// A link is only ever seen online by a check, so it cannot be seen online later than it was last checked.
			// Both are UTC text in one format, so the text comparison orders them correctly.
			b.ToTable(t => t.HasCheckConstraint("CK_DownloadUrls_LinkCheck", LinkCheckConstraintSql));
		});

		// The lookup tables are singular in the schema (Create.sql), unlike their DbSet names.
		Builder.Entity<CopyrightStatus>(b =>
		{
			b.ToTable("CopyrightStatus");
			b.HasKey(e => e.Id);
		});

		Builder.Entity<DownloadUrlStatus>(b =>
		{
			b.ToTable("DownloadUrlStatus");
			b.HasKey(e => e.Id);
		});

		Builder.Entity<DownloadUrlNote>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasIndex(e => e.DownloadUrlId);
		});

		Builder.Entity<ArticleTalkSubject>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasOne<User>().WithMany().HasForeignKey(e => e.PinnedByUserId).OnDelete(DeleteBehavior.SetNull);
			b.HasOne<User>().WithMany().HasForeignKey(e => e.RestrictedByUserId).OnDelete(DeleteBehavior.SetNull);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasIndex(e => new { e.SiteId, e.CanonicalArticleId });
		});

		Builder.Entity<ArticleTalkSubjectPost>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasIndex(e => new { e.ArticleTalkSubjectId, e.ParentTalkSubjectPostId });
		});

		Builder.Entity<Notification>(b =>
		{
			b.HasOne<User>().WithMany().HasForeignKey(e => e.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
			b.HasOne(e => e.Post).WithMany().HasForeignKey(e => e.PostId).OnDelete(DeleteBehavior.Cascade);
			b.HasIndex(e => new { e.PostId, e.RecipientUserId }).IsUnique().HasDatabaseName("UX_Notifications_Post_Recipient");
			b.HasIndex(e => new { e.RecipientUserId, e.SiteId, e.Culture, e.Id }, "IX_Notifications_Inbox")
				.IsDescending(false, false, false, true).HasFilter("DateHidden IS NULL");
			b.HasIndex(e => new { e.RecipientUserId, e.SiteId, e.Culture, e.Id }, "IX_Notifications_Unread")
				.IsDescending(false, false, false, true).HasFilter("DateHidden IS NULL AND DateRead IS NULL");
		});

		Builder.Entity<NotificationPreference>(b =>
		{
			b.HasOne<User>().WithMany().HasForeignKey(e => e.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
			b.HasKey(e => new { e.RecipientUserId, e.SiteId, e.Culture, e.Kind });
		});

		Builder.Entity<MutedTalkSubject>(b =>
		{
			b.HasOne<User>().WithMany().HasForeignKey(e => e.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
			b.HasKey(e => new { e.RecipientUserId, e.SiteId, e.Culture, e.SubjectId });
			b.HasOne<ArticleTalkSubject>().WithMany().HasForeignKey(e => e.SubjectId).OnDelete(DeleteBehavior.Cascade);
		});

		Builder.Entity<PrivateConversation>(b =>
		{
			b.HasKey(e => e.Id);
			b.Property(e => e.Subject).HasMaxLength(200);
			b.HasOne<User>().WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
		});

		Builder.Entity<PrivateConversationParticipant>(b =>
		{
			b.HasKey(e => new { e.ConversationId, e.UserId });
			b.HasIndex(e => new { e.UserId, e.ConversationId });
			b.HasOne(e => e.Conversation).WithMany(e => e.Participants).HasForeignKey(e => e.ConversationId).OnDelete(DeleteBehavior.Cascade);
			b.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.Conversation.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Conversation.Culture == _currentCulture);
		});

		Builder.Entity<PrivateMessage>(b =>
		{
			b.HasKey(e => e.Id);
			b.Property(e => e.Text).HasMaxLength(10000);
			b.HasIndex(e => new { e.ConversationId, e.Id });
			b.HasIndex(e => new { e.ConversationId, e.AuthorUserId });
			b.HasOne(e => e.Conversation).WithMany(e => e.Messages).HasForeignKey(e => e.ConversationId).OnDelete(DeleteBehavior.Cascade);
			b.HasOne<PrivateConversationParticipant>().WithMany().HasForeignKey(e => new { e.ConversationId, e.AuthorUserId }).OnDelete(DeleteBehavior.Restrict);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.Conversation.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Conversation.Culture == _currentCulture);
		});

		Builder.Entity<BookmarkList>(b =>
		{
			b.HasKey(e => e.Id);
			b.Property(e => e.Description).HasMaxLength(BookmarkList.MaxDescriptionLength);
			b.Property(e => e.IsPublic).HasDefaultValue(false);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasIndex(e => new { e.SiteId, e.CreatedByUserId });
			// Named so EF keeps it separate from the unnamed lookup index on the same columns: one active default list per user per site.
			b.HasIndex(e => new { e.SiteId, e.CreatedByUserId }, "UX_BookmarkLists_SiteId_CreatedByUserId_Default_Active")
				.IsUnique()
				.HasFilter("IsDefault = 1 AND DateDeleted IS NULL");
		});

		Builder.Entity<Bookmark>(b =>
		{
			b.HasKey(e => e.Id);
			b.Property(e => e.Notes).HasMaxLength(Bookmark.MaxNotesLength);
			b.HasIndex(e => new { e.BookmarkListId, e.CanonicalArticleId }, "UX_Bookmarks_BookmarkListId_CanonicalArticleId_Active")
				.IsUnique().HasFilter("DateDeleted IS NULL");
			b.HasIndex(e => new { e.BookmarkListId, e.DateCreated, e.Id }, "IX_Bookmarks_List_Recent_Active")
				.IsDescending(false, true, true).HasFilter("DateDeleted IS NULL");
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasIndex(e => new { e.SiteId, e.CanonicalArticleId, e.CreatedByUserId });
		});

		Builder.Entity<PublicationUploadCopyrightExemption>(b =>
		{
			b.HasKey(e => e.Id);
		});

		Builder.Entity<PublicationUploadQueueStatus>(b =>
		{
			b.HasKey(e => e.Id);
		});

		Builder.Entity<PublicationUploadQueue>(b =>
		{
			b.HasKey(e => e.Id);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
			b.HasIndex(e => e.SubmittedByUserId);
			b.HasIndex(e => new { e.StatusId, e.DateCreated });
			b.HasIndex(e => new { e.SiteId, e.CanonicalArticleId });
		});

		Builder.Entity<ArticleDomainRedirect>(b =>
		{
			b.ToTable("ArticleDomainRedirects");
			b.HasKey(e => e.Id);
			b.HasQueryFilter(SoftDeleteFilter, e => e.DateDeleted == null);
			b.HasQueryFilter(SiteFilter, e => _allowCrossSiteAndCultureQueries || e.SiteId == _currentSiteId);
			b.HasQueryFilter(CultureFilter, e => _allowCrossSiteAndCultureQueries || e.Culture == _currentCulture);
			b.HasIndex(e => e.Domain).IsUnique().HasFilter("DateDeleted IS NULL");
			b.HasIndex(e => new { e.SiteId, e.Culture, e.CanonicalArticleId });
		});

		Builder.Entity<TrustedLinkDomain>(b =>
		{
			b.ToTable("TrustedLinkDomains");
			b.HasKey(e => e.Id);
			b.HasIndex(e => e.Domain).IsUnique().HasFilter("Status IN (0, 1)").HasDatabaseName("UX_TrustedLinkDomains_Domain_Open");
			b.HasIndex(e => new { e.Status, e.DateProposed });
			b.HasIndex(e => e.ProposedByUserId);
		});

		Builder.Entity<EmailVerification>(b =>
		{
			b.ToTable("EmailVerifications");
			b.HasKey(e => e.Id);
			b.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
			b.Property(e => e.Purpose).HasConversion<string>();
			b.HasIndex(e => e.LinkTokenHash).IsUnique().HasDatabaseName("UX_EmailVerifications_LinkTokenHash");
			b.HasIndex(e => new { e.UserId, e.Purpose }).HasDatabaseName("IX_EmailVerifications_User_Purpose");
			b.HasIndex(e => new { e.NormalizedEmail, e.DateCreated }).HasDatabaseName("IX_EmailVerifications_Email_Created");
		});

		// SQLite does not support DateTimeOffset natively in ORDER BY, so we convert to string
		if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
		{
			foreach (Microsoft.EntityFrameworkCore.Metadata.IEntityType EntityType in Builder.Model.GetEntityTypes())
			{
				IEnumerable<Microsoft.EntityFrameworkCore.Metadata.IMutableProperty> Properties = EntityType.GetProperties()
					.Where(p => p.ClrType == typeof(DateTimeOffset)
								|| p.ClrType == typeof(DateTimeOffset?))
					.Cast<Microsoft.EntityFrameworkCore.Metadata.IMutableProperty>();

				foreach (Microsoft.EntityFrameworkCore.Metadata.IMutableProperty Property in Properties)
				{
					Property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.DateTimeOffsetToStringConverter());
				}

				IEnumerable<Microsoft.EntityFrameworkCore.Metadata.IMutableProperty> GuidProperties = EntityType.GetProperties()
					.Where(p => p.ClrType == typeof(Guid) || p.ClrType == typeof(Guid?))
					.Cast<Microsoft.EntityFrameworkCore.Metadata.IMutableProperty>();

				foreach (Microsoft.EntityFrameworkCore.Metadata.IMutableProperty Property in GuidProperties)
				{
					Property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.GuidToStringConverter());
				}
			}
		}
	}
}
