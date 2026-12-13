SELECT (SELECT count(*) FROM pragma_table_info('Notifications')
        WHERE name IN ('Id', 'RecipientUserId', 'SiteId', 'Culture', 'Kind', 'PostId', 'DateCreated', 'DateRead', 'DateHidden')) = 9
   AND EXISTS (SELECT 1 FROM pragma_index_list('ArticleRevisions') WHERE name = 'IX_ArticleRevisions_CurrentByCanonicalId' AND partial = 1)
   AND (SELECT count(*) FROM pragma_index_list('Notifications') WHERE "unique" = 1 AND name = 'UX_Notifications_Post_Recipient') = 1
   AND (SELECT count(*) FROM pragma_index_list('Notifications') WHERE partial = 1 AND name IN ('IX_Notifications_Inbox', 'IX_Notifications_Unread')) = 2
   AND (SELECT count(*) FROM pragma_table_info('NotificationPreferences') WHERE pk > 0) = 4
   AND (SELECT count(*) FROM pragma_table_info('MutedTalkSubjects') WHERE pk > 0) = 4
   AND (SELECT count(*) FROM pragma_foreign_key_list('Notifications') WHERE on_delete = 'CASCADE') = 2
   AND (SELECT count(*) FROM pragma_foreign_key_list('NotificationPreferences') WHERE on_delete = 'CASCADE') = 1
   AND (SELECT count(*) FROM pragma_foreign_key_list('MutedTalkSubjects') WHERE on_delete = 'CASCADE') = 2;
