-- Remove only the deleted BYTE file article and the two missing prototype uploads.
BEGIN IMMEDIATE;
CREATE TEMP TABLE ExpectedRows (Passed INTEGER NOT NULL CHECK (Passed = 1));

DELETE FROM ArticleRevisions
WHERE Id = 3 AND CanonicalArticleId = '5f49b7d2-1c33-4a7e-991b-13a5f685e6f1'
    AND CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29' AND IsCurrent = 0 AND DateDeleted IS NOT NULL;
INSERT INTO ExpectedRows VALUES (changes() = 1);

DELETE FROM FileRevisions
WHERE (Id = 1 AND CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29'
        AND NOT EXISTS (SELECT 1 FROM ArticleRevisions WHERE CanonicalFileId = '9c3d1ef0-60f2-4d5f-a4a3-1f9b88c56e29'))
    OR (Id = 17 AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3' AND IsCurrent = 0
        AND EXISTS (SELECT 1 FROM FileRevisions WHERE Id = 141 AND CanonicalFileId = '081aff83-a375-4579-b208-caa9a981bfe3'
            AND IsCurrent = 1 AND DateDeleted IS NULL));
INSERT INTO ExpectedRows VALUES (changes() = 2);
DROP TABLE ExpectedRows;
COMMIT;
