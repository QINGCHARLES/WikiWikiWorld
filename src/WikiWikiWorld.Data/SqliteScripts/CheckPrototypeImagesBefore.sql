SELECT EXISTS (SELECT 1 FROM FileRevisions WHERE Id = 141 AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3'
        AND IsCurrent = 1 AND DateDeleted IS NULL AND Filename = 'rdj-gq-style-0616-02.webp')
    AND EXISTS (SELECT 1 FROM ArticleRevisions WHERE Id = 151 AND CanonicalArticleId = 'e7e4d20c-d96b-4598-b3a7-9414f1ffd2f7'
        AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3' AND IsCurrent = 1 AND DateDeleted IS NULL)
    AND (SELECT count(*) FROM ArticleRevisions WHERE CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1'
        OR CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29') = 1
    AND (SELECT count(*) FROM FileRevisions WHERE CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29') = 1
    AND EXISTS (SELECT 1 FROM ArticleRevisions WHERE Id = 3 AND DateDeleted IS NOT NULL AND IsCurrent = 0
        AND CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1' AND CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29')
    AND EXISTS (SELECT 1 FROM FileRevisions WHERE Id = 1 AND CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29'
        AND Filename = 'byte-volume-1-issue-1-september-1975-cover.jpg')
    AND EXISTS (SELECT 1 FROM FileRevisions WHERE Id = 17 AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3'
        AND Filename = '8667180e-ca9c-405c-af07-eae70a626e0c.jpg' AND IsCurrent = 0)
    AND NOT EXISTS (SELECT 1 FROM ArticleCategoryMemberships WHERE ArticleRevisionId = 3)
    AND NOT EXISTS (SELECT 1 FROM ArticleCultureLinks WHERE CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1')
    AND NOT EXISTS (SELECT 1 FROM ArticleTalkSubjects WHERE CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1')
    AND NOT EXISTS (SELECT 1 FROM Bookmarks WHERE CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1')
    AND NOT EXISTS (SELECT 1 FROM PublicationUploadQueue WHERE CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1')
    AND NOT EXISTS (SELECT 1 FROM ArticleDomainRedirects WHERE CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1');
