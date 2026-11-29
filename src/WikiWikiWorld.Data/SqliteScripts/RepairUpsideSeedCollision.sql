-- One-time Magazedia production repair. Preserve the retired Upside revisions
-- and hide the unrelated GQ revision that was inserted under the same article ID.
BEGIN IMMEDIATE;

CREATE TEMP TABLE ExpectedUpsideState (Matches INTEGER NOT NULL CHECK (Matches = 1));

INSERT INTO ExpectedUpsideState
SELECT
    (SELECT count(*) FROM ArticleRevisions
     WHERE SiteId = 1 AND Culture = 'en' AND UrlSlug = 'upside'
       AND IsCurrent AND DateDeleted IS NULL) = 2
    AND (SELECT count(*) FROM ArticleRevisions
         WHERE SiteId = 1 AND Culture = 'en' AND UrlSlug = 'gq-franchise' AND DateDeleted IS NULL) = 1
    AND EXISTS (
        SELECT 1 FROM ArticleRevisions
        WHERE Id = 2492 AND CanonicalArticleId = 'f76257af-38df-4cb0-a890-164eb9551021'
          AND SiteId = 1 AND Culture = 'en' AND Type = 0 AND UrlSlug = 'upside'
          AND IsCurrent AND DateDeleted IS NULL
    )
    AND EXISTS (
        SELECT 1 FROM ArticleRevisions
        WHERE Id = 17 AND CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5'
          AND SiteId = 1 AND Culture = 'en' AND Type = 0 AND UrlSlug = 'gq-franchise'
          AND NOT IsCurrent AND DateDeleted IS NULL
    )
    AND NOT EXISTS (SELECT 1 FROM Bookmarks WHERE CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5')
    AND NOT EXISTS (SELECT 1 FROM ArticleTalkSubjects WHERE CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5')
    AND NOT EXISTS (SELECT 1 FROM ArticleCultureLinks WHERE CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5')
    AND NOT EXISTS (SELECT 1 FROM ArticleDomainRedirects WHERE CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5')
    AND NOT EXISTS (SELECT 1 FROM PublicationUploadQueue WHERE CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5');

UPDATE ArticleRevisions
SET IsCurrent = 0
WHERE Id = 162 AND CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5'
  AND SiteId = 1 AND Culture = 'en' AND Type = 0 AND UrlSlug = 'upside'
  AND IsCurrent AND DateDeleted IS NULL;

INSERT INTO ExpectedUpsideState VALUES (changes());

UPDATE ArticleRevisions
SET DateDeleted = strftime('%Y-%m-%d %H:%M:%f+00:00', 'now')
WHERE Id = 17;

DROP TABLE ExpectedUpsideState;
COMMIT;
