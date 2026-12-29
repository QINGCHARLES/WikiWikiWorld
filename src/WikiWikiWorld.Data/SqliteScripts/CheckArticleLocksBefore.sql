SELECT NOT EXISTS (SELECT 1 FROM sqlite_schema WHERE name IN ('ArticleLocks', 'IX_ArticleLocks_LockedByUserId'))
   AND EXISTS (SELECT 1 FROM sqlite_schema WHERE type = 'table' AND name = 'Users');
