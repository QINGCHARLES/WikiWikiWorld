SELECT (SELECT count(*) FROM pragma_table_info('ArticleLocks')) = 7
   AND (SELECT group_concat(name) FROM (SELECT name FROM pragma_table_info('ArticleLocks') WHERE pk > 0 ORDER BY pk)) = 'SiteId,Culture,CanonicalArticleId'
   AND (SELECT group_concat(name) FROM (SELECT name FROM pragma_table_info('ArticleLocks') WHERE "notnull" = 0 ORDER BY cid)) = 'Reason,LockedByUserId'
   AND EXISTS (SELECT 1 FROM pragma_table_list WHERE name = 'ArticleLocks' AND strict = 1)
   AND EXISTS (SELECT 1 FROM pragma_foreign_key_list('ArticleLocks')
               WHERE "from" = 'LockedByUserId' AND "table" = 'Users' AND "to" = 'Id' AND on_delete = 'SET NULL')
   AND EXISTS (SELECT 1 FROM sqlite_schema WHERE type = 'index' AND name = 'IX_ArticleLocks_LockedByUserId')
   AND NOT EXISTS (SELECT 1 FROM ArticleLocks);
