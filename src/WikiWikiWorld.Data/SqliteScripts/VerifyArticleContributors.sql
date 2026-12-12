SELECT EXISTS (
    SELECT 1 FROM pragma_index_list('ArticleRevisions')
    WHERE name = 'IX_ArticleRevisions_ArticleContributors' AND "unique" = 0 AND partial = 1
)
AND (SELECT group_concat(name, ',') FROM (
    SELECT name FROM pragma_index_info('IX_ArticleRevisions_ArticleContributors') ORDER BY seqno
)) = 'CanonicalArticleId,CreatedByUserId,DateCreated'
AND (SELECT sql FROM sqlite_schema WHERE type = 'index' AND name = 'IX_ArticleRevisions_ArticleContributors')
    LIKE '%WHERE DateDeleted IS NULL';
