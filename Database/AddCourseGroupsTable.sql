-- =====================================================================
-- University Timetabling System — Add CourseGroups table (v11)
-- =====================================================================
-- Fixes: SqlException "Invalid object name 'CourseGroups'"
--        from DashboardReportService.cs at .Include(c => c.CourseGroups)
--
-- Safe to run multiple times. Does NOT delete any data, columns, or tables.
-- =====================================================================

USE [YourDatabaseNameHere];   -- ⚠ change to your actual database name
GO

-- ── CourseGroups: junction table between Courses and Groups ─────────
IF OBJECT_ID(N'[CourseGroups]', N'U') IS NULL
AND OBJECT_ID(N'[Courses]', N'U') IS NOT NULL
AND OBJECT_ID(N'[Groups]',  N'U') IS NOT NULL
BEGIN
    CREATE TABLE [CourseGroups] (
        [Id]       INT NOT NULL IDENTITY(1,1),
        [CourseId] INT NOT NULL,
        [GroupId]  INT NOT NULL,
        CONSTRAINT [PK_CourseGroups] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseGroups_Courses_CourseId]
            FOREIGN KEY ([CourseId]) REFERENCES [Courses]([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CourseGroups_Groups_GroupId]
            FOREIGN KEY ([GroupId])  REFERENCES [Groups]([Id])  ON DELETE CASCADE
    );

    CREATE UNIQUE INDEX [IX_CourseGroups_CourseId_GroupId]
        ON [CourseGroups] ([CourseId], [GroupId]);

    CREATE INDEX [IX_CourseGroups_GroupId] ON [CourseGroups] ([GroupId]);

    PRINT 'CourseGroups table created successfully.';
END
ELSE
BEGIN
    PRINT 'CourseGroups already exists (or required parent tables missing) — skipped.';
END
GO

-- ── Buildings: created defensively for very old databases ───────────
IF OBJECT_ID(N'[Buildings]', N'U') IS NULL
BEGIN
    CREATE TABLE [Buildings] (
        [Id]          INT           NOT NULL IDENTITY(1,1),
        [NameAr]      NVARCHAR(150) NOT NULL DEFAULT '',
        [NameEn]      NVARCHAR(150) NOT NULL DEFAULT '',
        [Code]        NVARCHAR(20)  NOT NULL DEFAULT '',
        [FloorsCount] INT           NOT NULL DEFAULT 1,
        [Description] NVARCHAR(500) NULL,
        [Location]    NVARCHAR(200) NULL,
        [IsActive]    BIT           NOT NULL DEFAULT 1,
        [CreatedAt]   DATETIME2     NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT [PK_Buildings] PRIMARY KEY ([Id])
    );
    PRINT 'Buildings table created successfully.';
END
GO

PRINT '=================================================';
PRINT 'Done. CourseGroups & Buildings checks complete.';
PRINT '=================================================';
GO
