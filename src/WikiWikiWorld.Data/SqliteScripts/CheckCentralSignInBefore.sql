SELECT (SELECT COUNT(*) FROM Roles
        WHERE NormalizedName IN ('ADMINISTRATOR', 'SENIOR EDITOR', 'MODERATOR', 'BOT') AND DateDeleted IS NULL) = 4
    AND NOT EXISTS (SELECT 1 FROM sqlite_schema WHERE name IN ('OpenIddictApplications', 'OpenIddictScopes', 'OpenIddictAuthorizations', 'OpenIddictTokens'))
    AND NOT EXISTS (
        SELECT 1 FROM Roles
        WHERE NormalizedName IN ('CATALOGUE VIEWER', 'CATALOGUE EDITOR')
           OR Id IN ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a05', '3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a06')
    );
