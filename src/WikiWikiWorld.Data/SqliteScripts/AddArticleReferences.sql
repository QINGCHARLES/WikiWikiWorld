-- Apply once to an existing database, before starting code that saves article references.
-- The table starts empty: run the backfill-references command afterwards. Article rows are not changed.
PRAGMA foreign_keys = ON;

BEGIN IMMEDIATE;

CREATE TABLE ArticleReferences (
    ArticleRevisionId INTEGER NOT NULL,
    TargetSlug TEXT NOT NULL,
    Kind INTEGER NOT NULL,
    CONSTRAINT PK_ArticleReferences PRIMARY KEY (ArticleRevisionId, TargetSlug, Kind),
    CONSTRAINT FK_ArticleReferences_ArticleRevisions_ArticleRevisionId
        FOREIGN KEY (ArticleRevisionId) REFERENCES ArticleRevisions (Id) ON DELETE CASCADE
) STRICT, WITHOUT ROWID;

CREATE INDEX IX_ArticleReferences_TargetSlug_Kind_ArticleRevisionId
    ON ArticleReferences (TargetSlug, Kind, ArticleRevisionId);

COMMIT;
