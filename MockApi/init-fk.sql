/*
    DatabaseFeederMockFk: same tables as init.sql, but EVERY relationship is a real, trusted foreign key.
    Use it to check that bulk inserts still work when the database enforces the constraints.
    Re-runnable: creates the database if missing, then drops and recreates every table.
    Run with SSMS or: sqlcmd -S "localhost\SQLExpress" -E -C -i init-fk.sql

    Differences with init.sql:
      - Separate database (DatabaseFeederMockFk), so both schemas can live side by side.
      - The three naming-only columns get a constraint in SQL only. The EF model is unchanged,
        so EF (and the feeder) still see them as plain Guid? columns, not foreign keys:
            Computers.UserId   -> Users.Id       FK_Computers_Users_UserId
            Desks.UserId       -> Users.Id       FK_Desks_Users_UserId
            Desks.ComputerId   -> Computers.Id   FK_Desks_Computers_ComputerId

    FKs also declared in EF (same as init.sql):
        Users.DepartmentId, Users.ManagerId, UserProfiles.UserId, Departments.HeadUserId,
        Computers.ComputerModelId, Installations.ComputerId, Installations.SoftwareId,
        UserSoftwareLicenses.UserId, UserSoftwareLicenses.SoftwareId
*/

IF DB_ID(N'DatabaseFeederMockFk') IS NULL
    CREATE DATABASE [DatabaseFeederMockFk];
GO

USE [DatabaseFeederMockFk];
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
    [UserId]          uniqueidentifier NULL, -- SQL-only FK (no EF navigation)
    CONSTRAINT [PK_Computers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Computers_ComputerModels_ComputerModelId] FOREIGN KEY ([ComputerModelId]) REFERENCES [dbo].[ComputerModels] ([Id]),
    CONSTRAINT [FK_Computers_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id])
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
    [UserId]     uniqueidentifier NULL, -- SQL-only FK (no EF navigation)
    [ComputerId] uniqueidentifier NULL, -- SQL-only FK (no EF navigation)
    CONSTRAINT [PK_Desks] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Desks_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [dbo].[Users] ([Id]),
    CONSTRAINT [FK_Desks_Computers_ComputerId] FOREIGN KEY ([ComputerId]) REFERENCES [dbo].[Computers] ([Id])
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

-- Every FK must be enabled and trusted. After a feeder run without EnableForeignKeyConstraints(),
-- or after the feeder's delete step, run this query again: those constraints show up as not trusted.
SELECT OBJECT_NAME(parent_object_id) AS [Table], name AS [ForeignKey], is_disabled, is_not_trusted
FROM sys.foreign_keys
ORDER BY [Table], [ForeignKey];

COMMIT TRANSACTION;
GO
