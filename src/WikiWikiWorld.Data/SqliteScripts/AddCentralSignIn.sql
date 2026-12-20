-- Apply once through the maintenance runner with CheckCentralSignInBefore.sql and VerifyCentralSignIn.sql.
-- Apply BEFORE turning on CentralSignIn in configuration; older releases ignore everything added here.
-- Adds the two magazedia.org catalogue roles (no one is given a role here; use the grant-role command) and the
-- four OpenIddict 7 tables that hold sign-in clients and tokens. See doc/central-sign-in.md.
BEGIN IMMEDIATE;

INSERT INTO Roles (Id, Name, NormalizedName, ConcurrencyStamp, DateCreated, DateDeleted) VALUES
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a05', 'Catalogue Viewer', 'CATALOGUE VIEWER', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e05', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL),
    ('3b6f5a0e-6d1c-4c59-9a43-0d5f7c1e2a06', 'Catalogue Editor', 'CATALOGUE EDITOR', '9d0c6e52-1b7a-4f6e-8d3e-5a2b7c4f1e06', strftime('%Y-%m-%d %H:%M:%f', 'now') || '+00:00', NULL);

CREATE TABLE OpenIddictApplications (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictApplications PRIMARY KEY,
    ApplicationType TEXT NULL,
    ClientId TEXT NULL,
    ClientSecret TEXT NULL,
    ClientType TEXT NULL,
    ConcurrencyToken TEXT NULL,
    ConsentType TEXT NULL,
    DisplayName TEXT NULL,
    DisplayNames TEXT NULL,
    JsonWebKeySet TEXT NULL,
    Permissions TEXT NULL,
    PostLogoutRedirectUris TEXT NULL,
    Properties TEXT NULL,
    RedirectUris TEXT NULL,
    Requirements TEXT NULL,
    Settings TEXT NULL
) STRICT;
CREATE UNIQUE INDEX IX_OpenIddictApplications_ClientId ON OpenIddictApplications (ClientId);

CREATE TABLE OpenIddictScopes (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictScopes PRIMARY KEY,
    ConcurrencyToken TEXT NULL,
    Description TEXT NULL,
    Descriptions TEXT NULL,
    DisplayName TEXT NULL,
    DisplayNames TEXT NULL,
    Name TEXT NULL,
    Properties TEXT NULL,
    Resources TEXT NULL
) STRICT;
CREATE UNIQUE INDEX IX_OpenIddictScopes_Name ON OpenIddictScopes (Name);

CREATE TABLE OpenIddictAuthorizations (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictAuthorizations PRIMARY KEY,
    ApplicationId TEXT NULL,
    ConcurrencyToken TEXT NULL,
    CreationDate TEXT NULL,
    Properties TEXT NULL,
    Scopes TEXT NULL,
    Status TEXT NULL,
    Subject TEXT NULL,
    Type TEXT NULL,
    CONSTRAINT FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId
        FOREIGN KEY (ApplicationId) REFERENCES OpenIddictApplications (Id)
) STRICT;
CREATE INDEX IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type
    ON OpenIddictAuthorizations (ApplicationId, Status, Subject, Type);

CREATE TABLE OpenIddictTokens (
    Id TEXT NOT NULL CONSTRAINT PK_OpenIddictTokens PRIMARY KEY,
    ApplicationId TEXT NULL,
    AuthorizationId TEXT NULL,
    ConcurrencyToken TEXT NULL,
    CreationDate TEXT NULL,
    ExpirationDate TEXT NULL,
    Payload TEXT NULL,
    Properties TEXT NULL,
    RedemptionDate TEXT NULL,
    ReferenceId TEXT NULL,
    Status TEXT NULL,
    Subject TEXT NULL,
    Type TEXT NULL,
    CONSTRAINT FK_OpenIddictTokens_OpenIddictApplications_ApplicationId
        FOREIGN KEY (ApplicationId) REFERENCES OpenIddictApplications (Id),
    CONSTRAINT FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId
        FOREIGN KEY (AuthorizationId) REFERENCES OpenIddictAuthorizations (Id)
) STRICT;
CREATE INDEX IX_OpenIddictTokens_ApplicationId_Status_Subject_Type
    ON OpenIddictTokens (ApplicationId, Status, Subject, Type);
CREATE INDEX IX_OpenIddictTokens_AuthorizationId ON OpenIddictTokens (AuthorizationId);
CREATE UNIQUE INDEX IX_OpenIddictTokens_ReferenceId ON OpenIddictTokens (ReferenceId);

COMMIT;
