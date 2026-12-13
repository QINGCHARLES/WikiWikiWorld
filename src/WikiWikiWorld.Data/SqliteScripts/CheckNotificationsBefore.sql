SELECT (SELECT count(*) FROM sqlite_schema WHERE type = 'table'
        AND name IN ('Users', 'ArticleTalkSubjects', 'ArticleTalkSubjectPosts', 'ArticleRevisions')) = 4
   AND NOT EXISTS (SELECT 1 FROM sqlite_schema
        WHERE name IN ('Notifications', 'NotificationPreferences', 'MutedTalkSubjects', 'IX_ArticleRevisions_CurrentByCanonicalId'));
