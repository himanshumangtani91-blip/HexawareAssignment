-- =============================================================================
-- Country Document Submission API — Fictional Seed Data (T-SQL, Idempotent)
-- =============================================================================

IF NOT EXISTS (SELECT 1 FROM dbo.Countries)
BEGIN
    SET IDENTITY_INSERT dbo.Countries ON;
    INSERT INTO dbo.Countries (CountryId, Code, Name) VALUES
        (1, N'FRD', N'Freedonia'),
        (2, N'SLV', N'Sylvania'),
        (3, N'ELB', N'Elbonia');
    SET IDENTITY_INSERT dbo.Countries OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles)
BEGIN
    SET IDENTITY_INSERT dbo.Roles ON;
    INSERT INTO dbo.Roles (RoleId, Name, Description) VALUES
        (1, N'CountryEditor',   N'Creates submissions, uploads drafts, submits Step 1, and completes Step 2 distribution within authorized countries.'),
        (2, N'CountryReviewer', N'Approves or returns assigned Country Decision submissions within authorized countries.');
    SET IDENTITY_INSERT dbo.Roles OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    SET IDENTITY_INSERT dbo.Users ON;
    INSERT INTO dbo.Users (UserId, UserKey, DisplayName, Email, IsActive) VALUES
        (1, N'editor-frd-1',   N'Elena Vance',      N'elena.vance@freedonia.example',    1),
        (2, N'editor-frd-2',   N'Marcus Chen',      N'marcus.chen@freedonia.example',    1),
        (3, N'reviewer-frd-1', N'Priya Nair',       N'priya.nair@freedonia.example',     1),
        (4, N'reviewer-frd-2', N'David Okafor',     N'david.okafor@freedonia.example',   1),
        (5, N'editor-slv-1',   N'Sofia Lindqvist',  N'sofia.lindqvist@sylvania.example', 1),
        (6, N'reviewer-slv-1', N'Tariq Al-Mansoor', N'tariq.almansoor@sylvania.example', 1),
        (7, N'editor-elb-1',   N'Nadia Kovalenko',  N'nadia.kovalenko@elbonia.example',  1),
        (8, N'reviewer-elb-1', N'Mateo Silva',      N'mateo.silva@elbonia.example',      1);
    SET IDENTITY_INSERT dbo.Users OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.UserCountryRoles)
BEGIN
    SET IDENTITY_INSERT dbo.UserCountryRoles ON;
    INSERT INTO dbo.UserCountryRoles (UserCountryRoleId, UserId, CountryId, RoleId) VALUES
        (1, 1, 1, 1),
        (2, 2, 1, 1),
        (3, 3, 1, 2),
        (4, 4, 1, 2),
        (5, 5, 2, 1),
        (6, 6, 2, 2),
        (7, 7, 3, 1),
        (8, 8, 3, 2);
    SET IDENTITY_INSERT dbo.UserCountryRoles OFF;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.DistributionRecipients)
BEGIN
    SET IDENTITY_INSERT dbo.DistributionRecipients ON;
    INSERT INTO dbo.DistributionRecipients (RecipientId, RecipientKey, CountryId, Name, Department, IsActive) VALUES
        (1, N'rcp-frd-ministry', 1, N'Freedonia Ministry of Finance', N'Fiscal Policy Bureau',       1),
        (2, N'rcp-frd-cabinet',  1, N'Freedonia Cabinet Secretariat', N'Official Gazette Office',    1),
        (3, N'rcp-slv-treasury', 2, N'Sylvania National Treasury',    N'Country Operations Desk',    1),
        (4, N'rcp-slv-registry', 2, N'Sylvania Public Registry',      N'Document Distribution Unit', 1),
        (5, N'rcp-elb-council',  3, N'Elbonia Policy Council',        N'Executive Secretariat',      1);
    SET IDENTITY_INSERT dbo.DistributionRecipients OFF;
END;
