-- Precheck: neither link-check column exists yet.
SELECT NOT EXISTS (
    SELECT 1 FROM pragma_table_info('DownloadUrls') WHERE name IN ('DateLinkChecked', 'DateLinkOnline')
);
