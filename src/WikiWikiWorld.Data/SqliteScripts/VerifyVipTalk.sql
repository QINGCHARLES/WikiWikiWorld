SELECT (SELECT count(*) FROM pragma_table_info('ArticleTalkSubjects')
        WHERE name IN ('DateRestricted', 'RestrictedByUserId') AND type = 'TEXT' AND "notnull" = 0) = 2
   AND EXISTS (SELECT 1 FROM pragma_foreign_key_list('ArticleTalkSubjects')
               WHERE "from" = 'RestrictedByUserId' AND "table" = 'Users' AND "to" = 'Id' AND on_delete = 'SET NULL')
   AND (SELECT count(*) FROM Roles WHERE Name = 'VIP' AND NormalizedName = 'VIP' AND DateDeleted IS NULL) = 1
   AND NOT EXISTS (SELECT 1 FROM ArticleTalkSubjects WHERE DateRestricted IS NOT NULL);
