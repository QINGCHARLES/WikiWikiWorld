SELECT
    (SELECT count(*) FROM ArticleRevisions
     WHERE SiteId = 1 AND Culture = 'en' AND UrlSlug = 'upside'
       AND IsCurrent AND DateDeleted IS NULL) = 1
    AND EXISTS (
        SELECT 1 FROM ArticleRevisions
        WHERE SiteId = 1 AND Culture = 'en' AND Type = 0 AND UrlSlug = 'upside'
          AND CanonicalArticleId = 'f76257af-38df-4cb0-a890-164eb9551021'
          AND IsCurrent AND DateDeleted IS NULL
    )
    AND (SELECT count(*) FROM ArticleRevisions
         WHERE Id IN (16, 162) AND CanonicalArticleId = 'd46bd6d2-47c7-4da5-ae15-02fe789671b5'
           AND UrlSlug = 'upside' AND NOT IsCurrent AND DateDeleted IS NULL) = 2
    AND EXISTS (
        SELECT 1 FROM ArticleRevisions
        WHERE Id = 17 AND UrlSlug = 'gq-franchise' AND NOT IsCurrent AND DateDeleted IS NOT NULL
    )
    AND NOT EXISTS (
        SELECT 1 FROM ArticleRevisions
        WHERE SiteId = 1 AND Culture = 'en' AND UrlSlug = 'gq-franchise' AND DateDeleted IS NULL
    );
