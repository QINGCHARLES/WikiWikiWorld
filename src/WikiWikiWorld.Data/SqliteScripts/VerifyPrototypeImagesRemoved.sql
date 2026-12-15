SELECT EXISTS (SELECT 1 FROM FileRevisions WHERE Id = 141 AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3'
        AND IsCurrent = 1 AND DateDeleted IS NULL AND Filename = 'rdj-gq-style-0616-02.webp')
    AND EXISTS (SELECT 1 FROM ArticleRevisions WHERE Id = 151 AND CanonicalArticleId = 'e7e4d20c-d96b-4598-b3a7-9414f1ffd2f7'
        AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3' AND IsCurrent = 1 AND DateDeleted IS NULL)
    AND NOT EXISTS (SELECT 1 FROM ArticleRevisions WHERE Id = 3 OR CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1'
        OR CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29')
    AND NOT EXISTS (SELECT 1 FROM FileRevisions WHERE Id IN (1, 17) OR CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29');
