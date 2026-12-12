SELECT (SELECT count(*) FROM pragma_table_info('ArticleTalkSubjects')
        WHERE name IN ('DatePinned', 'PinnedByUserId') AND type = 'TEXT' AND "notnull" = 0) = 2
   AND EXISTS (SELECT 1 FROM pragma_foreign_key_list('ArticleTalkSubjects')
               WHERE "from" = 'PinnedByUserId' AND "table" = 'Users' AND "to" = 'Id' AND on_delete = 'SET NULL');
