-- One active download record per file hash on a site, so {{DownloadsBox <hash>}} always resolves to one record.
-- Deleted records (DateDeleted set) may repeat a hash. The application refuses duplicates itself; this is the backstop.
-- Apply with deploy/db-update.sh, with CheckDownloadUrlsUniqueActiveHashBefore.sql as the precheck and
-- VerifyDownloadUrlsUniqueActiveHash.sql as the verification. Additive: older application builds are unaffected.
BEGIN IMMEDIATE;
CREATE UNIQUE INDEX UX_DownloadUrls_SiteId_HashSha256_Active ON DownloadUrls (SiteId, HashSha256) WHERE DateDeleted IS NULL;
COMMIT;
