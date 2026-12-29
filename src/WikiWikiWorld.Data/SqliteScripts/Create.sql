PRAGMA foreign_keys = ON;

CREATE TABLE Users (
    Id TEXT NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    UserName TEXT NULL,
    NormalizedUserName TEXT NULL,
    Email TEXT NULL,
    NormalizedEmail TEXT NULL,
    EmailConfirmed INTEGER NOT NULL,
    PasswordHash TEXT NULL,
    SecurityStamp TEXT NULL,
    ConcurrencyStamp TEXT NULL,
    PhoneNumber TEXT NULL,
    PhoneNumberConfirmed INTEGER NOT NULL DEFAULT 0,
    TwoFactorEnabled INTEGER NOT NULL,
    LockoutEnd TEXT NULL,
    LockoutEnabled INTEGER NOT NULL,
    AccessFailedCount INTEGER NOT NULL,
    ProfilePicGuid TEXT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL,
    IsDisabled INTEGER NOT NULL DEFAULT 0 CHECK (IsDisabled IN (0, 1)),
    DateHumanChecked TEXT NULL
);

CREATE UNIQUE INDEX IX_Users_NormalizedUserName ON Users (NormalizedUserName);
CREATE INDEX IX_Users_NormalizedEmail ON Users (NormalizedEmail);

-- Verification and password-reset emails. Only hashes of the link token and code are stored.
CREATE TABLE EmailVerifications (
    Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    UserId TEXT NOT NULL REFERENCES Users (Id) ON DELETE CASCADE,
    Purpose TEXT NOT NULL CHECK (Purpose IN ('Verify', 'Reset')),
    NormalizedEmail TEXT NOT NULL,
    LinkTokenHash TEXT NOT NULL,
    CodeHash TEXT NOT NULL,
    CodeSalt TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateLinkExpires TEXT NOT NULL,
    DateCodeExpires TEXT NOT NULL,
    FailedCodeAttempts INTEGER NOT NULL DEFAULT 0,
    DateConsumed TEXT NULL
);

CREATE UNIQUE INDEX UX_EmailVerifications_LinkTokenHash ON EmailVerifications (LinkTokenHash);
CREATE INDEX IX_EmailVerifications_User_Purpose ON EmailVerifications (UserId, Purpose);
CREATE INDEX IX_EmailVerifications_Email_Created ON EmailVerifications (NormalizedEmail, DateCreated);

CREATE TABLE Roles (
    Id TEXT NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Name TEXT NULL,
    NormalizedName TEXT NULL,
    ConcurrencyStamp TEXT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL
);

CREATE UNIQUE INDEX IX_Roles_NormalizedName ON Roles (NormalizedName);

CREATE TABLE UserRoles (
    UserId TEXT NOT NULL,
    RoleId TEXT NOT NULL,
    CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId),
    CONSTRAINT FK_UserRoles_Roles_RoleId FOREIGN KEY (RoleId) REFERENCES Roles (Id) ON DELETE CASCADE,
    CONSTRAINT FK_UserRoles_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_UserRoles_RoleId ON UserRoles (RoleId);

CREATE TABLE UserClaims (
    Id INTEGER NOT NULL CONSTRAINT PK_UserClaims PRIMARY KEY AUTOINCREMENT,
    UserId TEXT NOT NULL,
    ClaimType TEXT NULL,
    ClaimValue TEXT NULL,
    CONSTRAINT FK_UserClaims_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_UserClaims_UserId ON UserClaims (UserId);

CREATE TABLE UserLogins (
    LoginProvider TEXT NOT NULL,
    ProviderKey TEXT NOT NULL,
    ProviderDisplayName TEXT NULL,
    UserId TEXT NOT NULL,
    CONSTRAINT PK_UserLogins PRIMARY KEY (LoginProvider, ProviderKey),
    CONSTRAINT FK_UserLogins_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_UserLogins_UserId ON UserLogins (UserId);

CREATE TABLE RoleClaims (
    Id INTEGER NOT NULL CONSTRAINT PK_RoleClaims PRIMARY KEY AUTOINCREMENT,
    RoleId TEXT NOT NULL,
    ClaimType TEXT NULL,
    ClaimValue TEXT NULL,
    CONSTRAINT FK_RoleClaims_Roles_RoleId FOREIGN KEY (RoleId) REFERENCES Roles (Id) ON DELETE CASCADE
);

CREATE INDEX IX_RoleClaims_RoleId ON RoleClaims (RoleId);

CREATE TABLE UserTokens (
    UserId TEXT NOT NULL,
    LoginProvider TEXT NOT NULL,
    Name TEXT NOT NULL,
    Value TEXT NULL,
    CONSTRAINT PK_UserTokens PRIMARY KEY (UserId, LoginProvider, Name),
    CONSTRAINT FK_UserTokens_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE TABLE ArticleRevisions (
    Id INTEGER NOT NULL CONSTRAINT PK_ArticleRevisions PRIMARY KEY AUTOINCREMENT,
    CanonicalArticleId TEXT NOT NULL,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    Title TEXT NOT NULL,
    DisplayTitle TEXT NULL,
    UrlSlug TEXT NOT NULL,
    IsCurrent INTEGER NOT NULL,
    Type INTEGER NOT NULL,
    Text TEXT NOT NULL,
    CanonicalFileId TEXT NULL,
    RevisionReason TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL,
    CONSTRAINT FK_ArticleRevisions_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_ArticleRevisions_CreatedByUserId ON ArticleRevisions (CreatedByUserId);
CREATE INDEX IX_ArticleRevisions_ArticleContributors ON ArticleRevisions (CanonicalArticleId, CreatedByUserId, DateCreated) WHERE DateDeleted IS NULL;
CREATE INDEX IX_ArticleRevisions_SiteId_Culture_UrlSlug_DateCreated ON ArticleRevisions (SiteId, Culture, UrlSlug, DateCreated);
CREATE INDEX IX_ArticleRevisions_SiteId_Culture_UrlSlug_IsCurrent ON ArticleRevisions (SiteId, Culture, UrlSlug, IsCurrent);
CREATE INDEX IX_ArticleRevisions_Sitemap_Html ON ArticleRevisions (SiteId, Culture, Type, Title COLLATE NOCASE, Id, UrlSlug, DisplayTitle) WHERE IsCurrent AND DateDeleted IS NULL;
CREATE INDEX IX_ArticleRevisions_Sitemap_Xml ON ArticleRevisions (SiteId, Culture, Type, Id, UrlSlug, DateCreated) WHERE IsCurrent AND DateDeleted IS NULL;

CREATE TABLE ArticleCategoryMemberships (
    ArticleRevisionId INTEGER NOT NULL,
    CategorySlug TEXT NOT NULL,
    CONSTRAINT PK_ArticleCategoryMemberships PRIMARY KEY (ArticleRevisionId, CategorySlug),
    CONSTRAINT FK_ArticleCategoryMemberships_ArticleRevisions_ArticleRevisionId
        FOREIGN KEY (ArticleRevisionId) REFERENCES ArticleRevisions (Id) ON DELETE CASCADE
) STRICT;

CREATE INDEX IX_ArticleCategoryMemberships_CategorySlug_ArticleRevisionId
    ON ArticleCategoryMemberships (CategorySlug, ArticleRevisionId);

CREATE TABLE ArticleReferences (
    ArticleRevisionId INTEGER NOT NULL,
    TargetSlug TEXT NOT NULL,
    Kind INTEGER NOT NULL,
    CONSTRAINT PK_ArticleReferences PRIMARY KEY (ArticleRevisionId, TargetSlug, Kind),
    CONSTRAINT FK_ArticleReferences_ArticleRevisions_ArticleRevisionId
        FOREIGN KEY (ArticleRevisionId) REFERENCES ArticleRevisions (Id) ON DELETE CASCADE
) STRICT, WITHOUT ROWID;

CREATE INDEX IX_ArticleReferences_TargetSlug_Kind_ArticleRevisionId
    ON ArticleReferences (TargetSlug, Kind, ArticleRevisionId);

CREATE TABLE FileRevisions (
    Id INTEGER NOT NULL CONSTRAINT PK_FileRevisions PRIMARY KEY AUTOINCREMENT,
    CanonicalFileId TEXT NOT NULL,
    IsCurrent INTEGER NOT NULL,
    Type INTEGER NOT NULL,
    Filename TEXT NOT NULL,
    MimeType TEXT NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    Source TEXT NULL,
    RevisionReason TEXT NOT NULL,
    SourceAndRevisionReasonCulture TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL,
    ImageWidthPixels INTEGER NULL,
    ImageHeightPixels INTEGER NULL,
    StagingUploadId TEXT NULL,
    CONSTRAINT FK_FileRevisions_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_FileRevisions_CanonicalFileId_DateCreated ON FileRevisions (CanonicalFileId, DateCreated DESC);
CREATE UNIQUE INDEX UX_FileRevisions_StagingUploadId ON FileRevisions (StagingUploadId) WHERE StagingUploadId IS NOT NULL;
CREATE INDEX IX_FileRevisions_CreatedByUserId ON FileRevisions (CreatedByUserId);

CREATE TABLE ArticleCultureLinks (
    Id INTEGER NOT NULL CONSTRAINT PK_ArticleCultureLinks PRIMARY KEY AUTOINCREMENT,
    SiteId INTEGER NOT NULL,
    CanonicalArticleId TEXT NOT NULL,
    ArticleCultureLinkGroupId TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DeletedByUserId TEXT NULL,
    DateDeleted TEXT NULL,
    CONSTRAINT FK_ArticleCultureLinks_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    CONSTRAINT FK_ArticleCultureLinks_Users_DeletedByUserId FOREIGN KEY (DeletedByUserId) REFERENCES Users (Id)
);

CREATE INDEX IX_ArticleCultureLinks_CreatedByUserId ON ArticleCultureLinks (CreatedByUserId);
CREATE INDEX IX_ArticleCultureLinks_DeletedByUserId ON ArticleCultureLinks (DeletedByUserId);
CREATE INDEX IX_ArticleCultureLinks_SiteId_CanonicalArticleId ON ArticleCultureLinks (SiteId, CanonicalArticleId);
CREATE INDEX IX_ArticleCultureLinks_GroupId_Active ON ArticleCultureLinks (ArticleCultureLinkGroupId) WHERE DateDeleted IS NULL;
CREATE UNIQUE INDEX UX_ArticleCultureLinks_SiteId_CanonicalArticleId_Active ON ArticleCultureLinks (SiteId, CanonicalArticleId) WHERE DateDeleted IS NULL;

CREATE TABLE ArticleLocks (
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    CanonicalArticleId TEXT NOT NULL,
    AllowedRoles TEXT NOT NULL CHECK (json_valid(AllowedRoles)),
    Reason TEXT NULL,
    LockedByUserId TEXT NULL,
    DateLocked TEXT NOT NULL,
    CONSTRAINT PK_ArticleLocks PRIMARY KEY (SiteId, Culture, CanonicalArticleId),
    CONSTRAINT FK_ArticleLocks_Users_LockedByUserId FOREIGN KEY (LockedByUserId) REFERENCES Users (Id) ON DELETE SET NULL
) STRICT;

CREATE INDEX IX_ArticleLocks_LockedByUserId ON ArticleLocks (LockedByUserId);

CREATE TABLE CopyrightStatus (
    Id INTEGER NOT NULL CONSTRAINT PK_CopyrightStatus PRIMARY KEY AUTOINCREMENT,
    Status TEXT NOT NULL
);

CREATE TABLE DownloadUrlStatus (
    Id INTEGER NOT NULL CONSTRAINT PK_DownloadUrlStatus PRIMARY KEY AUTOINCREMENT,
    Status TEXT NOT NULL
);

CREATE TABLE DownloadUrls (
    Id INTEGER NOT NULL CONSTRAINT PK_DownloadUrls PRIMARY KEY AUTOINCREMENT,
    SiteId INTEGER NOT NULL,
    HashSha256 TEXT NOT NULL,
    Filename TEXT NOT NULL,
    OriginalFilename TEXT NOT NULL,
    MimeType TEXT NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    DownloadUrls TEXT NULL,
    Quality INTEGER NULL,
    NeedsOcr INTEGER NULL,
    IsComplete INTEGER NULL,
    Description TEXT NULL,
    FilenameChanged INTEGER NOT NULL,
    NeedsRedeployment INTEGER NOT NULL,
    CopyrightStatusId INTEGER NULL,
    DownloadUrlStatusId INTEGER NULL,
    UploadedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateModified TEXT NULL,
    DateDeleted TEXT NULL,
    DateLinkChecked TEXT NULL,
    DateLinkOnline TEXT NULL CONSTRAINT CK_DownloadUrls_LinkCheck CHECK (DateLinkOnline IS NULL OR (DateLinkChecked IS NOT NULL AND DateLinkOnline <= DateLinkChecked))
);

CREATE INDEX IX_DownloadUrls_SiteId_HashSha256 ON DownloadUrls (SiteId, HashSha256);
CREATE UNIQUE INDEX UX_DownloadUrls_SiteId_HashSha256_Active ON DownloadUrls (SiteId, HashSha256) WHERE DateDeleted IS NULL;

CREATE TABLE DownloadUrlNotes (
    Id INTEGER NOT NULL CONSTRAINT PK_DownloadUrlNotes PRIMARY KEY AUTOINCREMENT,
    DownloadUrlId INTEGER NOT NULL,
    UserId TEXT NOT NULL,
    Culture TEXT NOT NULL,
    Text TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    CONSTRAINT FK_DownloadUrlNotes_DownloadUrls_DownloadUrlId FOREIGN KEY (DownloadUrlId) REFERENCES DownloadUrls (Id) ON DELETE CASCADE,
    CONSTRAINT FK_DownloadUrlNotes_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_DownloadUrlNotes_DownloadUrlId ON DownloadUrlNotes (DownloadUrlId);

CREATE TABLE ArticleTalkSubjects (
    Id INTEGER NOT NULL CONSTRAINT PK_ArticleTalkSubjects PRIMARY KEY AUTOINCREMENT,
    SiteId INTEGER NOT NULL,
    CanonicalArticleId TEXT NOT NULL,
    Subject TEXT NOT NULL,
    UrlSlug TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL,
    DatePinned TEXT NULL,
    PinnedByUserId TEXT NULL REFERENCES Users (Id) ON DELETE SET NULL,
    DateRestricted TEXT NULL,
    RestrictedByUserId TEXT NULL REFERENCES Users (Id) ON DELETE SET NULL,
    CONSTRAINT FK_ArticleTalkSubjects_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_ArticleTalkSubjects_CreatedByUserId ON ArticleTalkSubjects (CreatedByUserId);
CREATE INDEX IX_ArticleTalkSubjects_SiteId_CanonicalArticleId ON ArticleTalkSubjects (SiteId, CanonicalArticleId);

CREATE TABLE ArticleTalkSubjectPosts (
    Id INTEGER NOT NULL CONSTRAINT PK_ArticleTalkSubjectPosts PRIMARY KEY AUTOINCREMENT,
    ArticleTalkSubjectId INTEGER NOT NULL,
    ParentTalkSubjectPostId INTEGER NULL,
    Text TEXT NOT NULL,
    HasBeenEdited INTEGER NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateModified TEXT NULL,
    DateDeleted TEXT NULL,
    CONSTRAINT FK_ArticleTalkSubjectPosts_ArticleTalkSubjects_ArticleTalkSubjectId FOREIGN KEY (ArticleTalkSubjectId) REFERENCES ArticleTalkSubjects (Id) ON DELETE CASCADE,
    CONSTRAINT FK_ArticleTalkSubjectPosts_ArticleTalkSubjectPosts_ParentTalkSubjectPostId FOREIGN KEY (ParentTalkSubjectPostId) REFERENCES ArticleTalkSubjectPosts (Id),
    CONSTRAINT FK_ArticleTalkSubjectPosts_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_ArticleTalkSubjectPosts_ArticleTalkSubjectId ON ArticleTalkSubjectPosts (ArticleTalkSubjectId);
CREATE INDEX IX_ArticleTalkSubjectPosts_CreatedByUserId ON ArticleTalkSubjectPosts (CreatedByUserId);
CREATE INDEX IX_ArticleTalkSubjectPosts_ParentTalkSubjectPostId ON ArticleTalkSubjectPosts (ParentTalkSubjectPostId);
CREATE INDEX IX_ArticleTalkSubjectPosts_SubjectId_ParentId_Active ON ArticleTalkSubjectPosts (ArticleTalkSubjectId, ParentTalkSubjectPostId);

-- Look up one live article per topic in the inbox and avatar count.
CREATE INDEX IX_ArticleRevisions_CurrentByCanonicalId ON ArticleRevisions (CanonicalArticleId, SiteId, Culture)
    WHERE IsCurrent AND DateDeleted IS NULL;

CREATE TABLE Notifications (
    Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    RecipientUserId TEXT NOT NULL REFERENCES Users (Id) ON DELETE CASCADE,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    Kind TEXT NOT NULL,
    PostId INTEGER NOT NULL REFERENCES ArticleTalkSubjectPosts (Id) ON DELETE CASCADE,
    DateCreated TEXT NOT NULL,
    DateRead TEXT NULL,
    DateHidden TEXT NULL
);

CREATE UNIQUE INDEX UX_Notifications_Post_Recipient ON Notifications (PostId, RecipientUserId);
CREATE INDEX IX_Notifications_Inbox ON Notifications (RecipientUserId, SiteId, Culture, Id DESC) WHERE DateHidden IS NULL;
CREATE INDEX IX_Notifications_Unread ON Notifications (RecipientUserId, SiteId, Culture, Id DESC) WHERE DateHidden IS NULL AND DateRead IS NULL;

CREATE TABLE NotificationPreferences (
    RecipientUserId TEXT NOT NULL REFERENCES Users (Id) ON DELETE CASCADE,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    Kind TEXT NOT NULL,
    Enabled INTEGER NOT NULL,
    PRIMARY KEY (RecipientUserId, SiteId, Culture, Kind)
);

CREATE TABLE MutedTalkSubjects (
    RecipientUserId TEXT NOT NULL REFERENCES Users (Id) ON DELETE CASCADE,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    SubjectId INTEGER NOT NULL REFERENCES ArticleTalkSubjects (Id) ON DELETE CASCADE,
    PRIMARY KEY (RecipientUserId, SiteId, Culture, SubjectId)
);

CREATE INDEX IX_MutedTalkSubjects_SubjectId ON MutedTalkSubjects (SubjectId);

CREATE TABLE PrivateConversations (
    Id TEXT NOT NULL CONSTRAINT PK_PrivateConversations PRIMARY KEY,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    Subject TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    CONSTRAINT FK_PrivateConversations_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE RESTRICT
) STRICT;

CREATE INDEX IX_PrivateConversations_CreatedByUserId ON PrivateConversations (CreatedByUserId);

CREATE TABLE PrivateConversationParticipants (
    ConversationId TEXT NOT NULL,
    UserId TEXT NOT NULL,
    LastReadMessageId INTEGER NULL,
    CONSTRAINT PK_PrivateConversationParticipants PRIMARY KEY (ConversationId, UserId),
    CONSTRAINT FK_PrivateConversationParticipants_PrivateConversations_ConversationId FOREIGN KEY (ConversationId) REFERENCES PrivateConversations (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PrivateConversationParticipants_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE RESTRICT
) STRICT;

CREATE INDEX IX_PrivateConversationParticipants_UserId_ConversationId ON PrivateConversationParticipants (UserId, ConversationId);

CREATE TABLE PrivateMessages (
    Id INTEGER NOT NULL CONSTRAINT PK_PrivateMessages PRIMARY KEY AUTOINCREMENT,
    ConversationId TEXT NOT NULL,
    AuthorUserId TEXT NOT NULL,
    Text TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    CONSTRAINT FK_PrivateMessages_PrivateConversations_ConversationId FOREIGN KEY (ConversationId) REFERENCES PrivateConversations (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PrivateMessages_PrivateConversationParticipants_ConversationId_AuthorUserId FOREIGN KEY (ConversationId, AuthorUserId) REFERENCES PrivateConversationParticipants (ConversationId, UserId) ON DELETE RESTRICT
) STRICT;

CREATE INDEX IX_PrivateMessages_ConversationId_Id ON PrivateMessages (ConversationId, Id);
CREATE INDEX IX_PrivateMessages_ConversationId_AuthorUserId ON PrivateMessages (ConversationId, AuthorUserId);

CREATE TABLE BookmarkLists (
    Id INTEGER NOT NULL CONSTRAINT PK_BookmarkLists PRIMARY KEY AUTOINCREMENT,
    SiteId INTEGER NOT NULL,
    Name TEXT NOT NULL,
    IsDefault INTEGER NOT NULL DEFAULT 0,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateModified TEXT NULL,
    DateDeleted TEXT NULL,
    IsPublic INTEGER NOT NULL DEFAULT 0 CHECK (IsPublic IN (0, 1)),
    Description TEXT NULL,
    CONSTRAINT FK_BookmarkLists_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_BookmarkLists_CreatedByUserId ON BookmarkLists (CreatedByUserId);
CREATE INDEX IX_BookmarkLists_SiteId_CreatedByUserId ON BookmarkLists (SiteId, CreatedByUserId);
CREATE UNIQUE INDEX UX_BookmarkLists_SiteId_CreatedByUserId_Default_Active
    ON BookmarkLists (SiteId, CreatedByUserId) WHERE IsDefault = 1 AND DateDeleted IS NULL;

CREATE TABLE Bookmarks (
    Id INTEGER NOT NULL CONSTRAINT PK_Bookmarks PRIMARY KEY AUTOINCREMENT,
    BookmarkListId INTEGER NOT NULL,
    SiteId INTEGER NOT NULL,
    CanonicalArticleId TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL,
    Notes TEXT NULL,
    CONSTRAINT FK_Bookmarks_BookmarkLists_BookmarkListId FOREIGN KEY (BookmarkListId) REFERENCES BookmarkLists (Id) ON DELETE CASCADE,
    CONSTRAINT FK_Bookmarks_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
);

CREATE INDEX IX_Bookmarks_BookmarkListId ON Bookmarks (BookmarkListId);
CREATE INDEX IX_Bookmarks_List_Recent_Active ON Bookmarks (BookmarkListId, DateCreated DESC, Id DESC) WHERE DateDeleted IS NULL;
CREATE INDEX IX_Bookmarks_CreatedByUserId ON Bookmarks (CreatedByUserId);
CREATE INDEX IX_Bookmarks_SiteId_CanonicalArticleId_CreatedByUserId ON Bookmarks (SiteId, CanonicalArticleId, CreatedByUserId);
CREATE UNIQUE INDEX UX_Bookmarks_BookmarkListId_CanonicalArticleId_Active
    ON Bookmarks (BookmarkListId, CanonicalArticleId) WHERE DateDeleted IS NULL;

CREATE TABLE PublicationUploadCopyrightExemptions (
    Id INTEGER NOT NULL CONSTRAINT PK_PublicationUploadCopyrightExemptions PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL
);

CREATE UNIQUE INDEX UX_PublicationUploadCopyrightExemptions_Code
    ON PublicationUploadCopyrightExemptions (Code);

INSERT INTO PublicationUploadCopyrightExemptions (Code) VALUES
    ('PUBLICDOMAIN'),
    ('CREATIVECOMMONS'),
    ('EXPLICITPERMISSION'),
    ('FAIRUSE'),
    ('OWNCONTENT');

CREATE TABLE PublicationUploadQueueStatuses (
    Id INTEGER NOT NULL CONSTRAINT PK_PublicationUploadQueueStatuses PRIMARY KEY AUTOINCREMENT,
    Code TEXT NOT NULL
);

CREATE UNIQUE INDEX UX_PublicationUploadQueueStatuses_Code
    ON PublicationUploadQueueStatuses (Code);

INSERT INTO PublicationUploadQueueStatuses (Code) VALUES
    ('SUBMITTED'),
    ('DOWNLOADED'),
    ('BEINGCHECKED'),
    ('REJECTED'),
    ('ACCEPTED'),
    ('POSTED');

CREATE TABLE PublicationUploadQueue (
    Id INTEGER NOT NULL CONSTRAINT PK_PublicationUploadQueue PRIMARY KEY AUTOINCREMENT,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    CanonicalArticleId TEXT NULL,
    DownloadUrl TEXT NOT NULL,
    SitePassword TEXT NULL,
    ArchivePassword TEXT NULL,
    CopyrightExemptionId INTEGER NOT NULL,
    StatusId INTEGER NOT NULL,
    SubmitterNotes TEXT NULL,
    ReviewerNotes TEXT NULL,
    RejectionReason TEXT NULL,
    SubmittedByUserId TEXT NOT NULL,
    LastUpdatedByUserId TEXT NULL,
    DateCreated TEXT NOT NULL,
    DateStatusChanged TEXT NULL,
    DateDeleted TEXT NULL,
    CONSTRAINT FK_PublicationUploadQueue_Users_SubmittedByUserId
        FOREIGN KEY (SubmittedByUserId) REFERENCES Users (Id) ON DELETE CASCADE,
    CONSTRAINT FK_PublicationUploadQueue_Users_LastUpdatedByUserId
        FOREIGN KEY (LastUpdatedByUserId) REFERENCES Users (Id),
    CONSTRAINT FK_PublicationUploadQueue_CopyrightExemption
        FOREIGN KEY (CopyrightExemptionId) REFERENCES PublicationUploadCopyrightExemptions (Id),
    CONSTRAINT FK_PublicationUploadQueue_Status
        FOREIGN KEY (StatusId) REFERENCES PublicationUploadQueueStatuses (Id)
);

CREATE INDEX IX_PublicationUploadQueue_SubmittedByUserId ON PublicationUploadQueue (SubmittedByUserId);
CREATE INDEX IX_PublicationUploadQueue_StatusId_DateCreated ON PublicationUploadQueue (StatusId, DateCreated);
CREATE INDEX IX_PublicationUploadQueue_SiteId_CanonicalArticleId ON PublicationUploadQueue (SiteId, CanonicalArticleId);

CREATE TABLE ArticleDomainRedirects (
    Id INTEGER NOT NULL CONSTRAINT PK_ArticleDomainRedirects PRIMARY KEY AUTOINCREMENT,
    Domain TEXT NOT NULL,
    SiteId INTEGER NOT NULL,
    Culture TEXT NOT NULL,
    CanonicalArticleId TEXT NOT NULL,
    CreatedByUserId TEXT NOT NULL,
    DateCreated TEXT NOT NULL,
    DateDeleted TEXT NULL,
    CONSTRAINT FK_ArticleDomainRedirects_Users_CreatedByUserId
        FOREIGN KEY (CreatedByUserId) REFERENCES Users (Id) ON DELETE CASCADE
) STRICT;

CREATE UNIQUE INDEX UX_ArticleDomainRedirects_Domain
    ON ArticleDomainRedirects (Domain) WHERE DateDeleted IS NULL;
CREATE INDEX IX_ArticleDomainRedirects_SiteId_Culture_CanonicalArticleId
    ON ArticleDomainRedirects (SiteId, Culture, CanonicalArticleId);

-- Application roles (see AddRolesAndTrustedLinkDomains.sql; VIP from AddVipTalk.sql) and the reviewed trusted-link-domain list.
INSERT INTO Roles (Id, Name, NormalizedName, ConcurrencyStamp, DateCreated, DateDeleted) VALUES
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a01', 'Administrator', 'ADMINISTRATOR', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e01', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a02', 'Senior Editor', 'SENIOR EDITOR', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e02', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a03', 'Moderator', 'MODERATOR', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e03', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a04', 'Bot', 'BOT', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e04', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a05', 'Catalogue Viewer', 'CATALOGUE VIEWER', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e05', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a06', 'Catalogue Editor', 'CATALOGUE EDITOR', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e06', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a07', 'VIP', 'VIP', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e07', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL);

-- Sign-in clients and tokens for the central login (see AddCentralSignIn.sql).
CREATE TABLE OpenIddictApplications (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictApplications PRIMARY KEY,
    ApplicationType TEXT NULL,
    ClientId TEXT NULL,
    ClientSecret TEXT NULL,
    ClientType TEXT NULL,
    ConcurrencyToken TEXT NULL,
    ConsentType TEXT NULL,
    DisplayName TEXT NULL,
    DisplayNames TEXT NULL,
    JsonWebKeySet TEXT NULL,
    Permissions TEXT NULL,
    PostLogoutRedirectUris TEXT NULL,
    Properties TEXT NULL,
    RedirectUris TEXT NULL,
    Requirements TEXT NULL,
    Settings TEXT NULL
) STRICT;
CREATE UNIQUE INDEX IX_OpenIddictApplications_ClientId ON OpenIddictApplications (ClientId);

CREATE TABLE OpenIddictScopes (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictScopes PRIMARY KEY,
    ConcurrencyToken TEXT NULL,
    Description TEXT NULL,
    Descriptions TEXT NULL,
    DisplayName TEXT NULL,
    DisplayNames TEXT NULL,
    Name TEXT NULL,
    Properties TEXT NULL,
    Resources TEXT NULL
) STRICT;
CREATE UNIQUE INDEX IX_OpenIddictScopes_Name ON OpenIddictScopes (Name);

CREATE TABLE OpenIddictAuthorizations (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictAuthorizations PRIMARY KEY,
    ApplicationId TEXT NULL,
    ConcurrencyToken TEXT NULL,
    CreationDate TEXT NULL,
    Properties TEXT NULL,
    Scopes TEXT NULL,
    Status TEXT NULL,
    Subject TEXT NULL,
    Type TEXT NULL,
    CONSTRAINT FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId
        FOREIGN KEY (ApplicationId) REFERENCES OpenIddictApplications (Id)
) STRICT;
CREATE INDEX IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type
    ON OpenIddictAuthorizations (ApplicationId, Status, Subject, Type);

CREATE TABLE OpenIddictTokens (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictTokens PRIMARY KEY,
    ApplicationId TEXT NULL,
    AuthorizationId TEXT NULL,
    ConcurrencyToken TEXT NULL,
    CreationDate TEXT NULL,
    ExpirationDate TEXT NULL,
    Payload TEXT NULL,
    Properties TEXT NULL,
    RedemptionDate TEXT NULL,
    ReferenceId TEXT NULL,
    Status TEXT NULL,
    Subject TEXT NULL,
    Type TEXT NULL,
    CONSTRAINT FK_OpenIddictTokens_OpenIddictApplications_ApplicationId
        FOREIGN KEY (ApplicationId) REFERENCES OpenIddictApplications (Id),
    CONSTRAINT FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId
        FOREIGN KEY (AuthorizationId) REFERENCES OpenIddictAuthorizations (Id)
) STRICT;
CREATE INDEX IX_OpenIddictTokens_ApplicationId_Status_Subject_Type
    ON OpenIddictTokens (ApplicationId, Status, Subject, Type);
CREATE INDEX IX_OpenIddictTokens_AuthorizationId ON OpenIddictTokens (AuthorizationId);
CREATE UNIQUE INDEX IX_OpenIddictTokens_ReferenceId ON OpenIddictTokens (ReferenceId);

CREATE TABLE TrustedLinkDomains (
    Id INTEGER NOT NULL CONSTRAINT PK_TrustedLinkDomains PRIMARY KEY AUTOINCREMENT,
    Domain TEXT NOT NULL,
    Status INTEGER NOT NULL CHECK (Status IN (0, 1, 2, 3)),
    ProposalNote TEXT NOT NULL,
    ProposedByUserId TEXT NULL,
    DateProposed TEXT NOT NULL,
    ReviewedByUserId TEXT NULL,
    DateReviewed TEXT NULL,
    ReviewNote TEXT NULL,
    RevokedByUserId TEXT NULL,
    DateRevoked TEXT NULL,
    RevocationNote TEXT NULL,
    CONSTRAINT FK_TrustedLinkDomains_Users_ProposedByUserId
        FOREIGN KEY (ProposedByUserId) REFERENCES Users (Id) ON DELETE SET NULL,
    CONSTRAINT FK_TrustedLinkDomains_Users_ReviewedByUserId
        FOREIGN KEY (ReviewedByUserId) REFERENCES Users (Id) ON DELETE SET NULL,
    CONSTRAINT FK_TrustedLinkDomains_Users_RevokedByUserId
        FOREIGN KEY (RevokedByUserId) REFERENCES Users (Id) ON DELETE SET NULL
) STRICT;

-- At most one open (pending or trusted) row per domain; denied and revoked rows are history.
CREATE UNIQUE INDEX UX_TrustedLinkDomains_Domain_Open
    ON TrustedLinkDomains (Domain) WHERE Status IN (0, 1);
CREATE INDEX IX_TrustedLinkDomains_Status_DateProposed
    ON TrustedLinkDomains (Status, DateProposed);
CREATE INDEX IX_TrustedLinkDomains_ProposedByUserId
    ON TrustedLinkDomains (ProposedByUserId);

INSERT INTO TrustedLinkDomains (Domain, Status, ProposalNote, ProposedByUserId, DateProposed) VALUES
    ('gq.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00'),
    ('rollingstone.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00'),
    ('theverge.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00'),
    ('vogue.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00'),
    ('vanityfair.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00'),
    ('theatlantic.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00'),
    ('wired.com', 1, 'Carried over from the ApprovedLinkDomains configuration list.', NULL, strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00');
