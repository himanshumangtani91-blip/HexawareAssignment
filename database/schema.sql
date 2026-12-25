-- =============================================================================
-- Country Document Submission API — SQL Server LocalDB (.mdf) DDL (Database-First)
-- 9 normalized tables. Every table has an INT IDENTITY(1,1) primary key named <Entity>Id.
-- Roles is a separate master table referenced via RoleId foreign keys.
-- DocumentSnapshots stores both the editable draft (Outcome=0) and frozen submitted
-- snapshots (Outcome=1..3, VersionNumber=1,2,...), eliminating duplicate file tables.
-- All statuses, step types, outcomes, and audit events use INT enums
-- matching backend/CountryDocumentSubmission.Api/Enums/WorkflowEnums.cs.
-- =============================================================================

SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID(N'dbo.Countries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Countries (
        CountryId INT           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Countries PRIMARY KEY,
        Code      NVARCHAR(10)  NOT NULL CONSTRAINT UQ_Countries_Code UNIQUE,
        Name      NVARCHAR(100) NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles (
        RoleId      INT           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
        Name        NVARCHAR(64)  NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE,
        Description NVARCHAR(500) NULL
    );
END;

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId      INT           IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        UserKey     NVARCHAR(64)  NOT NULL CONSTRAINT UQ_Users_UserKey UNIQUE,
        DisplayName NVARCHAR(150) NOT NULL,
        Email       NVARCHAR(200) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
        IsActive    BIT           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1)
    );
END;

IF OBJECT_ID(N'dbo.UserCountryRoles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserCountryRoles (
        UserCountryRoleId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_UserCountryRoles PRIMARY KEY,
        UserId            INT NOT NULL CONSTRAINT FK_UserCountryRoles_Users     FOREIGN KEY REFERENCES dbo.Users(UserId)         ON DELETE CASCADE,
        CountryId         INT NOT NULL CONSTRAINT FK_UserCountryRoles_Countries FOREIGN KEY REFERENCES dbo.Countries(CountryId)  ON DELETE NO ACTION,
        RoleId            INT NOT NULL CONSTRAINT FK_UserCountryRoles_Roles     FOREIGN KEY REFERENCES dbo.Roles(RoleId)         ON DELETE NO ACTION,
        CONSTRAINT UX_UserCountryRoles_User_Country_Role UNIQUE (UserId, CountryId, RoleId)
    );

    CREATE INDEX IX_UserCountryRoles_CountryId ON dbo.UserCountryRoles (CountryId);
    CREATE INDEX IX_UserCountryRoles_RoleId    ON dbo.UserCountryRoles (RoleId);
END;

IF OBJECT_ID(N'dbo.DistributionRecipients', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DistributionRecipients (
        RecipientId  INT           IDENTITY(1,1) NOT NULL CONSTRAINT PK_DistributionRecipients PRIMARY KEY,
        RecipientKey NVARCHAR(64)  NOT NULL CONSTRAINT UQ_DistributionRecipients_RecipientKey UNIQUE,
        CountryId    INT           NOT NULL CONSTRAINT FK_DistributionRecipients_Countries FOREIGN KEY REFERENCES dbo.Countries(CountryId) ON DELETE NO ACTION,
        Name         NVARCHAR(150) NOT NULL,
        Department   NVARCHAR(150) NOT NULL,
        IsActive     BIT           NOT NULL CONSTRAINT DF_DistributionRecipients_IsActive DEFAULT (1)
    );

    CREATE INDEX IX_DistributionRecipients_CountryId ON dbo.DistributionRecipients (CountryId);
END;

IF OBJECT_ID(N'dbo.Submissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Submissions (
        SubmissionId     INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_Submissions PRIMARY KEY,
        CountryId        INT            NOT NULL CONSTRAINT FK_Submissions_Countries FOREIGN KEY REFERENCES dbo.Countries(CountryId) ON DELETE NO ACTION,
        Title            NVARCHAR(200)  NOT NULL,
        Description      NVARCHAR(2000) NULL,
        -- 1=Draft, 2=InReview, 3=ReturnedForRevision, 4=Approved, 5=Completed
        Status           INT            NOT NULL CONSTRAINT DF_Submissions_Status DEFAULT (1)
                                        CONSTRAINT CK_Submissions_Status CHECK (Status IN (1, 2, 3, 4, 5)),
        CreatedByUserId  INT            NOT NULL CONSTRAINT FK_Submissions_CreatedByUser FOREIGN KEY REFERENCES dbo.Users(UserId) ON DELETE NO ACTION,
        CreatedAtUtc     DATETIMEOFFSET NOT NULL,
        UpdatedAtUtc     DATETIMEOFFSET NOT NULL,
        ConcurrencyStamp INT            NOT NULL CONSTRAINT DF_Submissions_ConcurrencyStamp DEFAULT (1)
    );

    CREATE INDEX IX_Submissions_CountryId_Status ON dbo.Submissions (CountryId, Status);
END;

IF OBJECT_ID(N'dbo.DocumentSnapshots', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DocumentSnapshots (
        DocumentSnapshotId INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_DocumentSnapshots PRIMARY KEY,
        SubmissionId       INT            NOT NULL CONSTRAINT FK_DocumentSnapshots_Submissions FOREIGN KEY REFERENCES dbo.Submissions(SubmissionId) ON DELETE CASCADE,
        VersionNumber      INT            NULL     CONSTRAINT CK_DocumentSnapshots_VersionNumber CHECK (VersionNumber IS NULL OR VersionNumber >= 1),
        FileName           NVARCHAR(255)  NOT NULL,
        ContentType        NVARCHAR(150)  NOT NULL,
        SizeBytes          INT            NOT NULL CONSTRAINT CK_DocumentSnapshots_SizeBytes CHECK (SizeBytes > 0),
        Sha256Hash         NVARCHAR(64)   NOT NULL,
        StorageKey         NVARCHAR(500)  NOT NULL,
        SubmittedByUserId  INT            NOT NULL CONSTRAINT FK_DocumentSnapshots_SubmittedByUser  FOREIGN KEY REFERENCES dbo.Users(UserId) ON DELETE NO ACTION,
        SubmittedAtUtc     DATETIMEOFFSET NOT NULL,
        SubmissionNotes    NVARCHAR(2000) NULL,
        AssignedReviewerId INT            NULL     CONSTRAINT FK_DocumentSnapshots_AssignedReviewer FOREIGN KEY REFERENCES dbo.Users(UserId) ON DELETE NO ACTION,
        -- 0=Draft, 1=Pending, 2=Approved, 3=Returned
        Outcome            INT            NOT NULL CONSTRAINT DF_DocumentSnapshots_Outcome DEFAULT (0)
                                          CONSTRAINT CK_DocumentSnapshots_Outcome CHECK (Outcome IN (0, 1, 2, 3)),
        ReviewedByUserId   INT            NULL     CONSTRAINT FK_DocumentSnapshots_ReviewedByUser   FOREIGN KEY REFERENCES dbo.Users(UserId) ON DELETE NO ACTION,
        ReviewedAtUtc      DATETIMEOFFSET NULL,
        ReviewComments     NVARCHAR(2000) NULL,
        CONSTRAINT CK_DocumentSnapshots_DraftOrSubmitted CHECK (
            (Outcome = 0 AND VersionNumber IS NULL) OR
            (Outcome IN (1, 2, 3) AND VersionNumber >= 1 AND AssignedReviewerId IS NOT NULL)
        )
    );

    -- Enforce unique version numbers for all submitted snapshots
    CREATE UNIQUE INDEX UX_DocumentSnapshots_Submission_Version
        ON dbo.DocumentSnapshots (SubmissionId, VersionNumber)
        WHERE VersionNumber IS NOT NULL;

    -- Enforce at most one active working draft per submission (2-column key preserves 1:N EF scaffolding)
    CREATE UNIQUE INDEX UX_DocumentSnapshots_SingleDraft
        ON dbo.DocumentSnapshots (SubmissionId, Outcome)
        WHERE Outcome = 0;
END;

IF OBJECT_ID(N'dbo.WorkflowSteps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkflowSteps (
        WorkflowStepId     INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkflowSteps PRIMARY KEY,
        SubmissionId       INT            NOT NULL CONSTRAINT FK_WorkflowSteps_Submissions      FOREIGN KEY REFERENCES dbo.Submissions(SubmissionId)                ON DELETE CASCADE,
        StepOrder          INT            NOT NULL CONSTRAINT CK_WorkflowSteps_StepOrder        CHECK (StepOrder IN (1, 2)),
        -- 1=CountryDecision, 2=CountryDistribution
        StepType           INT            NOT NULL CONSTRAINT CK_WorkflowSteps_StepType         CHECK (StepType IN (1, 2)),
        AssignedReviewerId INT            NULL     CONSTRAINT FK_WorkflowSteps_AssignedReviewer FOREIGN KEY REFERENCES dbo.Users(UserId)                            ON DELETE NO ACTION,
        CurrentSnapshotId  INT            NULL     CONSTRAINT FK_WorkflowSteps_CurrentSnapshot  FOREIGN KEY REFERENCES dbo.DocumentSnapshots(DocumentSnapshotId)    ON DELETE NO ACTION,
        ApprovedSnapshotId INT            NULL     CONSTRAINT FK_WorkflowSteps_ApprovedSnapshot FOREIGN KEY REFERENCES dbo.DocumentSnapshots(DocumentSnapshotId)    ON DELETE NO ACTION,
        RecipientId        INT            NULL     CONSTRAINT FK_WorkflowSteps_Recipient        FOREIGN KEY REFERENCES dbo.DistributionRecipients(RecipientId)      ON DELETE NO ACTION,
        CompletedByUserId  INT            NULL     CONSTRAINT FK_WorkflowSteps_CompletedByUser  FOREIGN KEY REFERENCES dbo.Users(UserId)                            ON DELETE NO ACTION,
        CompletedAtUtc     DATETIMEOFFSET NULL,
        Notes              NVARCHAR(2000) NULL,
        CONSTRAINT CK_WorkflowSteps_FixedOrder CHECK (
            (StepOrder = 1 AND StepType = 1) OR
            (StepOrder = 2 AND StepType = 2)
        ),
        CONSTRAINT UX_WorkflowSteps_Submission_Order UNIQUE (SubmissionId, StepOrder),
        CONSTRAINT UX_WorkflowSteps_Submission_Type  UNIQUE (SubmissionId, StepType)
    );
END;

IF OBJECT_ID(N'dbo.AuditEntries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditEntries (
        AuditEntryId     INT            IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditEntries PRIMARY KEY,
        SubmissionId     INT            NOT NULL CONSTRAINT FK_AuditEntries_Submissions FOREIGN KEY REFERENCES dbo.Submissions(SubmissionId)           ON DELETE CASCADE,
        -- 1=SubmissionCreated, 2=DocumentUploaded, 3=DecisionSubmitted,
        -- 4=DecisionResubmitted, 5=DecisionApproved, 6=DecisionReturned, 7=DistributionCompleted
        EventType        INT            NOT NULL CONSTRAINT CK_AuditEntries_EventType   CHECK (EventType IN (1, 2, 3, 4, 5, 6, 7)),
        ActorUserId      INT            NOT NULL CONSTRAINT FK_AuditEntries_ActorUser   FOREIGN KEY REFERENCES dbo.Users(UserId)                       ON DELETE NO ACTION,
        ActorDisplayName NVARCHAR(150)  NOT NULL,
        ActorRoleId      INT            NOT NULL CONSTRAINT FK_AuditEntries_ActorRole   FOREIGN KEY REFERENCES dbo.Roles(RoleId)                       ON DELETE NO ACTION,
        -- NULL or 1=CountryDecision, 2=CountryDistribution
        StepType         INT            NULL     CONSTRAINT CK_AuditEntries_StepType    CHECK (StepType IS NULL OR StepType IN (1, 2)),
        SnapshotVersion  INT            NULL,
        TargetUserId     INT            NULL     CONSTRAINT FK_AuditEntries_TargetUser  FOREIGN KEY REFERENCES dbo.Users(UserId)                       ON DELETE NO ACTION,
        RecipientId      INT            NULL     CONSTRAINT FK_AuditEntries_Recipient   FOREIGN KEY REFERENCES dbo.DistributionRecipients(RecipientId) ON DELETE NO ACTION,
        Details          NVARCHAR(2000) NULL,
        OccurredAtUtc    DATETIMEOFFSET NOT NULL
    );

    CREATE INDEX IX_AuditEntries_Submission_OccurredAt ON dbo.AuditEntries (SubmissionId, OccurredAtUtc);
END;
