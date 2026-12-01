-- Verification: the index exists, is unique and partial, and covers SiteId then HashSha256.
SELECT EXISTS (
    SELECT 1 FROM pragma_index_list('DownloadUrls')
    WHERE name = 'UX_DownloadUrls_SiteId_HashSha256_Active' AND "unique" = 1 AND partial = 1
)
AND (SELECT group_concat(name, ',') FROM (SELECT name FROM pragma_index_info('UX_DownloadUrls_SiteId_HashSha256_Active') ORDER BY seqno)) = 'SiteId,HashSha256'
AND (SELECT sql FROM sqlite_master WHERE type = 'index' AND name = 'UX_DownloadUrls_SiteId_HashSha256_Active') LIKE '%WHERE DateDeleted IS NULL';
