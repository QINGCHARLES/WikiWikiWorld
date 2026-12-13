BEGIN IMMEDIATE;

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

COMMIT;
