/*
    DatabaseFeederMock schema for MockApi.Infrastructure.MockDbContext.
    Re-runnable: creates the database if missing, then drops and recreates every table.
    Matches context.Database.GenerateCreateScript() for the same model.
    Run with SSMS or: sqlcmd -S "localhost\SQLExpress" -E -C -i init.sql

    Declared FKs (EF navigation + SQL constraint):
        Users.DepartmentId            -> Departments.Id   (required)
        Users.ManagerId               -> Users.Id         (optional, self-reference)
        UserProfiles.UserId           -> Users.Id         (shared PK, 1-0..1)
        Departments.HeadUserId        -> Users.Id         (optional, circular)
        Computers.ComputerModelId     -> ComputerModels.Id (required)
        Installations.ComputerId      -> Computers.Id
        Installations.SoftwareId      -> Softwares.Id
        UserSoftwareLicenses.UserId   -> Users.Id         (EF-managed many-to-many)
        UserSoftwareLicenses.SoftwareId -> Softwares.Id

    Naming-only (no navigation, no constraint; map them in the feeder UI):
        Computers.UserId   -> Users.Id
        Desks.UserId       -> Users.Id
        Desks.ComputerId   -> Computers.Id
*/

IF DB_ID(N'DatabaseFeederMock') IS NULL
    CREATE DATABASE [DatabaseFeederMock];
GO

USE [DatabaseFeederMock];
GO

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Break the Departments <-> Users cycle before dropping.
IF OBJECT_ID(N'[dbo].[FK_Departments_Users_HeadUserId]', N'F') IS NOT NULL
    ALTER TABLE [dbo].[Departments] DROP CONSTRAINT [FK_Departments_Users_HeadUserId];

-- Children first.
DROP TABLE IF EXISTS [dbo].[UserSoftwareLicenses];
DROP TABLE IF EXISTS [dbo].[Installations];
DROP TABLE IF EXISTS [dbo].[Desks];
DROP TABLE IF EXISTS [dbo].[UserProfiles];
DROP TABLE IF EXISTS [dbo].[Computers];
DROP TABLE IF EXISTS [dbo].[Users];
DROP TABLE IF EXISTS [dbo].[Departments];
DROP TABLE IF EXISTS [dbo].[Softwares];
DROP TABLE IF EXISTS [dbo].[ComputerModels];

-- Parents first.
CREATE TABLE [dbo].[Departments] (
    [Id]         uniqueidentifier NOT NULL,
    [Name]       nvarchar(100)    NOT NULL,
    [CostCenter] nvarchar(20)     NULL,
    [HeadUserId] uniqueidentifier NULL,
    CONSTRAINT [PK_Departments] PRIMARY KEY ([Id])
);

CREATE TABLE [dbo].[Users] (
    [Id]           uniqueidentifier NOT NULL,
    [FirstName]    nvarchar(100)    NOT NULL,
    [LastName]     nvarchar(100)    NOT NULL,
    [Email]        nvarchar(256)    NULL,
    [HiredOn]      date             NOT NULL,
    [IsActive]     bit              NOT NULL,
    [DepartmentId] uniqueidentifier NOT NULL,
    [ManagerId]    uniqueidentifier NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Users_Departments_DepartmentId] FOREIGN KEY ([DepartmentId]) REFERENCES [dbo].[Departments] ([Id]),
    CONSTRAINT [FK_Users_Users_ManagerId] FOREIGN KEY ([ManagerId]) REFERENCES [dbo].[Users] ([Id])
);

-- Close the cycle now that Users exists.
ALTER TABLE [dbo].[Departments] ADD CONSTRAINT [FK_Departments_Users_HeadUserId]
    FOREIGN KEY ([HeadUserId]) REFERENCES [dbo].[Users] ([Id]);

CREATE TABLE [dbo].[UserProfiles] (
    [UserId]      uniqueidentifier NOT NULL,
    [PhoneNumber] nvarchar(30)     NULL,
    [Office]      nvarchar(100)    NULL,
    [Bio]         nvarchar(500)    NULL,
    CONSTRAINT [PK_UserProfiles] PRIMARY KEY ([UserId]),
    CONSTRAINT [FK_UserProfiles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[ComputerModels] (
    [Id]           uniqueidentifier NOT NULL,
    [Manufacturer] nvarchar(100)    NOT NULL,
    [Name]         nvarchar(100)    NOT NULL,
    [Type]         tinyint          NOT NULL,
    CONSTRAINT [PK_ComputerModels] PRIMARY KEY ([Id])
);

CREATE TABLE [dbo].[Computers] (
    [Id]              uniqueidentifier NOT NULL,
    [Hostname]        nvarchar(64)     NOT NULL,
    [SerialNumber]    nvarchar(64)     NULL,
    [PurchasedOn]     date             NOT NULL,
    [PurchasePrice]   decimal(10,2)    NOT NULL,
    [ComputerModelId] uniqueidentifier NOT NULL,
    [UserId]          uniqueidentifier NULL, -- naming-only, no FK
    CONSTRAINT [PK_Computers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Computers_ComputerModels_ComputerModelId] FOREIGN KEY ([ComputerModelId]) REFERENCES [dbo].[ComputerModels] ([Id])
);

CREATE TABLE [dbo].[Softwares] (
    [Id]        uniqueidentifier NOT NULL,
    [Name]      nvarchar(150)    NOT NULL,
    [Publisher] nvarchar(100)    NULL,
    CONSTRAINT [PK_Softwares] PRIMARY KEY ([Id])
);

CREATE TABLE [dbo].[Installations] (
    [Id]          uniqueidentifier NOT NULL,
    [ComputerId]  uniqueidentifier NOT NULL,
    [SoftwareId]  uniqueidentifier NOT NULL,
    [InstalledAt] datetime2(0)     NOT NULL,
    [Version]     nvarchar(32)     NOT NULL,
    CONSTRAINT [PK_Installations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Installations_Computers_ComputerId] FOREIGN KEY ([ComputerId]) REFERENCES [dbo].[Computers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Installations_Softwares_SoftwareId] FOREIGN KEY ([SoftwareId]) REFERENCES [dbo].[Softwares] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[UserSoftwareLicenses] (
    [Id]         uniqueidentifier NOT NULL,
    [SoftwareId] uniqueidentifier NOT NULL,
    [UserId]     uniqueidentifier NOT NULL,
    CONSTRAINT [PK_UserSoftwareLicenses] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserSoftwareLicenses_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserSoftwareLicenses_Softwares_SoftwareId] FOREIGN KEY ([SoftwareId]) REFERENCES [dbo].[Softwares] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [dbo].[Desks] (
    [Id]         uniqueidentifier NOT NULL,
    [Label]      nvarchar(20)     NOT NULL,
    [Building]   nvarchar(50)     NULL,
    [Floor]      int              NOT NULL,
    [UserId]     uniqueidentifier NULL, -- naming-only, no FK
    [ComputerId] uniqueidentifier NULL, -- naming-only, no FK
    CONSTRAINT [PK_Desks] PRIMARY KEY ([Id])
);

-- Indexes, named as EF names them.
CREATE INDEX [IX_Departments_HeadUserId]            ON [dbo].[Departments] ([HeadUserId]);
CREATE INDEX [IX_Users_DepartmentId]                ON [dbo].[Users] ([DepartmentId]);
CREATE INDEX [IX_Users_ManagerId]                   ON [dbo].[Users] ([ManagerId]);
CREATE INDEX [IX_Users_Email]                       ON [dbo].[Users] ([Email]);
CREATE INDEX [IX_Computers_ComputerModelId]         ON [dbo].[Computers] ([ComputerModelId]);
CREATE INDEX [IX_Computers_UserId]                  ON [dbo].[Computers] ([UserId]);
CREATE INDEX [IX_Softwares_Name]                    ON [dbo].[Softwares] ([Name]);
CREATE INDEX [IX_Installations_ComputerId]          ON [dbo].[Installations] ([ComputerId]);
CREATE INDEX [IX_Installations_SoftwareId]          ON [dbo].[Installations] ([SoftwareId]);
CREATE INDEX [IX_UserSoftwareLicenses_UserId]       ON [dbo].[UserSoftwareLicenses] ([UserId]);
CREATE INDEX [IX_UserSoftwareLicenses_SoftwareId]   ON [dbo].[UserSoftwareLicenses] ([SoftwareId]);
CREATE INDEX [IX_Desks_UserId]                      ON [dbo].[Desks] ([UserId]);
CREATE INDEX [IX_Desks_ComputerId]                  ON [dbo].[Desks] ([ComputerId]);

COMMIT TRANSACTION;
GO
