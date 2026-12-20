-- Apply once through the maintenance runner with CheckVipTalkBefore.sql and VerifyVipTalk.sql, BEFORE deploying the
-- release that reads ArticleTalkSubjects.DateRestricted. Adds the VIP role (no one is given it here; use grant-role)
-- and the two nullable columns that make a discussion topic VIP-only. Older builds ignore both.
BEGIN IMMEDIATE;
INSERT INTO Roles (Id, Name, NormalizedName, ConcurrencyStamp, DateCreated, DateDeleted) VALUES
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a07', 'VIP', 'VIP', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e07', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL);
ALTER TABLE ArticleTalkSubjects ADD COLUMN DateRestricted TEXT NULL;
ALTER TABLE ArticleTalkSubjects ADD COLUMN RestrictedByUserId TEXT NULL REFERENCES Users (Id) ON DELETE SET NULL;
COMMIT;
