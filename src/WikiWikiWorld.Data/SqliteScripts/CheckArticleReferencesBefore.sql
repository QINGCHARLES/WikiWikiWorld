SELECT EXISTS (SELECT 1 FROM pragma_table_info('ArticleRevisions') WHERE name = 'Id')
   AND NOT EXISTS (SELECT 1 FROM sqlite_schema WHERE name = 'ArticleReferences');
