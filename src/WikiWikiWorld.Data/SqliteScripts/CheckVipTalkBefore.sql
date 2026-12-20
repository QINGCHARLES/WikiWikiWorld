SELECT EXISTS (SELECT 1 FROM pragma_table_info('ArticleTalkSubjects') WHERE name = 'DatePinned')
   AND NOT EXISTS (SELECT 1 FROM pragma_table_info('ArticleTalkSubjects') WHERE name IN ('DateRestricted', 'RestrictedByUserId'))
   AND EXISTS (SELECT 1 FROM Roles WHERE NormalizedName = 'MODERATOR')
   AND NOT EXISTS (SELECT 1 FROM Roles WHERE NormalizedName = 'VIP' OR Id = '3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a07');
