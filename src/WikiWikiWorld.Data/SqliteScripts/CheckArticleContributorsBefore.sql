SELECT (SELECT COUNT(*) FROM pragma_table_info('ArticleRevisions')
        WHERE name IN ('CanonicalArticleId', 'CreatedByUserId', 'DateCreated', 'DateDeleted')) = 4
AND NOT EXISTS (SELECT 1 FROM sqlite_schema WHERE name = 'IX_ArticleRevisions_ArticleContributors');
