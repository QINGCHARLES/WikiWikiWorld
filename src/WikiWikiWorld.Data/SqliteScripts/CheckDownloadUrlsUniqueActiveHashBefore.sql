-- Precheck: the index is absent and no two active records share a site and hash.
SELECT NOT EXISTS (SELECT 1 FROM pragma_index_list('DownloadUrls') WHERE name = 'UX_DownloadUrls_SiteId_HashSha256_Active')
AND NOT EXISTS (
    SELECT 1 FROM DownloadUrls WHERE DateDeleted IS NULL
    GROUP BY SiteId, HashSha256 HAVING COUNT(*) > 1
);
