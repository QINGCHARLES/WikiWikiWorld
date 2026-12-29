-- Apply once through the maintenance runner with CheckArticleLocksBefore.sql and VerifyArticleLocks.sql, BEFORE
-- deploying the release that reads ArticleLocks. Adds the table that limits editing of an article to chosen roles and
-- locks nothing. Older builds ignore the table, so rolling back to one stops enforcing locks.
BEGIN IMMEDIATE;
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
COMMIT;
