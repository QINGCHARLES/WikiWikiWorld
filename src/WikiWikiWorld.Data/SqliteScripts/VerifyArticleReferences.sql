SELECT (SELECT count(*) FROM pragma_table_info('ArticleReferences') WHERE pk > 0 AND "notnull" = 1
        AND (name, type) IN (VALUES ('ArticleRevisionId', 'INTEGER'), ('TargetSlug', 'TEXT'), ('Kind', 'INTEGER'))) = 3
   AND (SELECT count(*) FROM pragma_foreign_key_list('ArticleReferences') WHERE "table" = 'ArticleRevisions' AND on_delete = 'CASCADE') = 1
   AND EXISTS (SELECT 1 FROM pragma_index_list('ArticleReferences') WHERE name = 'IX_ArticleReferences_TargetSlug_Kind_ArticleRevisionId')
   AND NOT EXISTS (SELECT 1 FROM pragma_foreign_key_check('ArticleReferences'));
