SELECT (SELECT COUNT(*) FROM Roles
        WHERE NormalizedName IN ('CATALOGUE VIEWER', 'CATALOGUE EDITOR') AND DateDeleted IS NULL) = 2
    AND (SELECT COUNT(*) FROM sqlite_schema WHERE type = 'table' AND name IN ('OpenIddictApplications', 'OpenIddictScopes', 'OpenIddictAuthorizations', 'OpenIddictTokens')) = 4
    AND (SELECT COUNT(*) FROM pragma_table_info('OpenIddictApplications')) = 16
    AND (SELECT COUNT(*) FROM pragma_table_info('OpenIddictTokens')) = 13
    AND (SELECT COUNT(*) FROM sqlite_schema WHERE type = 'index' AND name LIKE 'IX_OpenIddict%') = 6
    AND NOT EXISTS (SELECT 1 FROM pragma_foreign_key_check);
