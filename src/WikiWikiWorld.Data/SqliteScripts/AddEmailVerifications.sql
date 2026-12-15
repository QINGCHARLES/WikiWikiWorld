BEGIN IMMEDIATE;

-- When the account passed the one-off captcha after verifying its email (doc/account-security-plan.md, Phase 3).
ALTER TABLE Users ADD COLUMN DateHumanChecked TEXT NULL;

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

COMMIT;
