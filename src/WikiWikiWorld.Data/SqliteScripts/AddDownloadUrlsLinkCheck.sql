-- When each download's address was last checked with its host, and when a check last found it online.
-- Both start NULL (never checked). CK_DownloadUrls_LinkCheck keeps DateLinkOnline at or before DateLinkChecked.
-- Apply with deploy/db-update.sh, with CheckDownloadUrlsLinkCheckBefore.sql as the precheck and
-- VerifyDownloadUrlsLinkCheck.sql as the verification. Additive: older application builds are unaffected.
BEGIN IMMEDIATE;
ALTER TABLE DownloadUrls ADD COLUMN DateLinkChecked TEXT NULL;
ALTER TABLE DownloadUrls ADD COLUMN DateLinkOnline TEXT NULL CONSTRAINT CK_DownloadUrls_LinkCheck CHECK (DateLinkOnline IS NULL OR (DateLinkChecked IS NOT NULL AND DateLinkOnline <= DateLinkChecked));
COMMIT;
