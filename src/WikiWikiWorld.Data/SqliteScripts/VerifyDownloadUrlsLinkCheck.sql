-- Verification: both columns exist as nullable TEXT, the check constraint is in the table definition, and no row has a value yet.
SELECT (SELECT COUNT(*) FROM pragma_table_info('DownloadUrls')
        WHERE name IN ('DateLinkChecked', 'DateLinkOnline') AND type = 'TEXT' AND "notnull" = 0 AND dflt_value IS NULL) = 2
AND (SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'DownloadUrls') LIKE '%CONSTRAINT CK_DownloadUrls_LinkCheck CHECK (DateLinkOnline IS NULL OR (DateLinkChecked IS NOT NULL AND DateLinkOnline <= DateLinkChecked))%'
AND NOT EXISTS (SELECT 1 FROM DownloadUrls WHERE DateLinkChecked IS NOT NULL OR DateLinkOnline IS NOT NULL);
