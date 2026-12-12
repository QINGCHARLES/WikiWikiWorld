SELECT EXISTS (SELECT 1 FROM pragma_table_info('ArticleTalkSubjects') WHERE name = 'DateCreated')
   AND NOT EXISTS (SELECT 1 FROM pragma_table_info('ArticleTalkSubjects') WHERE name IN ('DatePinned', 'PinnedByUserId'));
