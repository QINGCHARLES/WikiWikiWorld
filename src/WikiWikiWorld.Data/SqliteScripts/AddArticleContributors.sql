-- Group active revisions by contributor within one article, including its history.
BEGIN IMMEDIATE;
CREATE INDEX IX_ArticleRevisions_ArticleContributors ON ArticleRevisions (CanonicalArticleId, CreatedByUserId, DateCreated) WHERE DateDeleted IS NULL;
COMMIT;
