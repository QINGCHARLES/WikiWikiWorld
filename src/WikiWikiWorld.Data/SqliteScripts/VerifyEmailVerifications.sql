SELECT EXISTS (SELECT 1 FROM pragma_table_info('Users') WHERE name = 'DateHumanChecked' AND type = 'TEXT' AND "notnull" = 0)
   AND (SELECT count(*) FROM pragma_table_info('EmailVerifications')
        WHERE name IN ('Id', 'UserId', 'Purpose', 'NormalizedEmail', 'LinkTokenHash', 'CodeHash', 'CodeSalt', 'DateCreated',
                       'DateLinkExpires', 'DateCodeExpires', 'FailedCodeAttempts', 'DateConsumed')) = 12
   AND (SELECT count(*) FROM pragma_index_list('EmailVerifications') WHERE "unique" = 1 AND name = 'UX_EmailVerifications_LinkTokenHash') = 1
   AND (SELECT count(*) FROM pragma_index_list('EmailVerifications')
        WHERE name IN ('IX_EmailVerifications_User_Purpose', 'IX_EmailVerifications_Email_Created')) = 2
   AND (SELECT count(*) FROM pragma_foreign_key_list('EmailVerifications') WHERE "table" = 'Users' AND on_delete = 'CASCADE') = 1;
