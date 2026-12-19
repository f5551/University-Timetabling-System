-- ============================================================
-- University Timetabling System
-- Safe Schema Update Script
-- Migration: AddMissingCourseSchedulingFields
-- ============================================================
-- Run this script against your SQL Server database when you see:
--   SqlException: Invalid column name 'AssignedInstructorId'
--   SqlException: Invalid column name 'RequiredRoomType'
--   SqlException: Invalid column name 'StudyYear'
--
-- All statements use IF NOT EXISTS guards — completely safe to
-- run on a database that already has some or all of these columns.
-- No data is deleted or modified.
-- ============================================================

USE [YourDatabaseNameHere];   -- << CHANGE THIS to your database name
GO

PRINT 'Starting safe schema update...';
GO

-- ============================================================
-- 1. Courses — fields missing from older databases
-- ============================================================

-- StudyYear (int, NOT NULL, default 1)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Courses]') AND name = N'StudyYear')
BEGIN
    ALTER TABLE [Courses] ADD [StudyYear] INT NOT NULL DEFAULT 1;
    PRINT 'Added: Courses.StudyYear';
END
ELSE
    PRINT 'Skip:  Courses.StudyYear already exists';
GO

-- RequiredRoomType (int, nullable — enum stored as int)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Courses]') AND name = N'RequiredRoomType')
BEGIN
    ALTER TABLE [Courses] ADD [RequiredRoomType] INT NULL;
    PRINT 'Added: Courses.RequiredRoomType';
END
ELSE
    PRINT 'Skip:  Courses.RequiredRoomType already exists';
GO

-- AssignedInstructorId (int, nullable FK → Instructors)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Courses]') AND name = N'AssignedInstructorId')
BEGIN
    ALTER TABLE [Courses] ADD [AssignedInstructorId] INT NULL;
    PRINT 'Added: Courses.AssignedInstructorId';

    -- Index
    IF NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_Courses_AssignedInstructorId'
          AND object_id = OBJECT_ID(N'[Courses]'))
    BEGIN
        CREATE INDEX [IX_Courses_AssignedInstructorId]
            ON [Courses] ([AssignedInstructorId]);
        PRINT 'Added: index IX_Courses_AssignedInstructorId';
    END

    -- Foreign Key (only if Instructors table exists)
    IF OBJECT_ID(N'[Instructors]') IS NOT NULL
       AND NOT EXISTS (
           SELECT 1 FROM sys.foreign_keys
           WHERE name = N'FK_Courses_Instructors_AssignedInstructorId')
    BEGIN
        ALTER TABLE [Courses]
            ADD CONSTRAINT [FK_Courses_Instructors_AssignedInstructorId]
            FOREIGN KEY ([AssignedInstructorId])
            REFERENCES [Instructors] ([Id])
            ON DELETE SET NULL;
        PRINT 'Added: FK_Courses_Instructors_AssignedInstructorId';
    END
END
ELSE
    PRINT 'Skip:  Courses.AssignedInstructorId already exists';
GO

-- ============================================================
-- 2. Courses — v9 scheduling columns (may also be missing)
-- ============================================================

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Courses]') AND name = N'SessionsPerWeek')
BEGIN
    ALTER TABLE [Courses] ADD [SessionsPerWeek] INT NOT NULL DEFAULT 1;
    PRINT 'Added: Courses.SessionsPerWeek';
END
ELSE
    PRINT 'Skip:  Courses.SessionsPerWeek already exists';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Courses]') AND name = N'SessionDurationMinutes')
BEGIN
    ALTER TABLE [Courses] ADD [SessionDurationMinutes] INT NOT NULL DEFAULT 90;
    PRINT 'Added: Courses.SessionDurationMinutes';
END
ELSE
    PRINT 'Skip:  Courses.SessionDurationMinutes already exists';
GO

-- ============================================================
-- 3. Timetables — v9 columns
-- ============================================================

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Timetables]') AND name = N'ProgramId')
BEGIN
    ALTER TABLE [Timetables] ADD [ProgramId] INT NULL;
    PRINT 'Added: Timetables.ProgramId';

    IF NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_Timetables_ProgramId'
          AND object_id = OBJECT_ID(N'[Timetables]'))
        CREATE INDEX [IX_Timetables_ProgramId] ON [Timetables] ([ProgramId]);

    IF OBJECT_ID(N'[Programs]') IS NOT NULL
       AND NOT EXISTS (
           SELECT 1 FROM sys.foreign_keys
           WHERE name = N'FK_Timetables_Programs_ProgramId')
    BEGIN
        ALTER TABLE [Timetables]
            ADD CONSTRAINT [FK_Timetables_Programs_ProgramId]
            FOREIGN KEY ([ProgramId]) REFERENCES [Programs] ([Id])
            ON DELETE SET NULL;
        PRINT 'Added: FK_Timetables_Programs_ProgramId';
    END
END
ELSE
    PRINT 'Skip:  Timetables.ProgramId already exists';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[Timetables]') AND name = N'AllowedDays')
BEGIN
    ALTER TABLE [Timetables] ADD [AllowedDays] NVARCHAR(300) NOT NULL
        DEFAULT 'Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday';
    PRINT 'Added: Timetables.AllowedDays';
END
ELSE
    PRINT 'Skip:  Timetables.AllowedDays already exists';
GO

-- ============================================================
-- 4. ScheduleEntries — v9 columns
-- ============================================================

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[ScheduleEntries]') AND name = N'DurationMinutes')
BEGIN
    ALTER TABLE [ScheduleEntries] ADD [DurationMinutes] INT NOT NULL DEFAULT 90;
    PRINT 'Added: ScheduleEntries.DurationMinutes';
END
ELSE
    PRINT 'Skip:  ScheduleEntries.DurationMinutes already exists';
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[ScheduleEntries]') AND name = N'Notes')
BEGIN
    ALTER TABLE [ScheduleEntries] ADD [Notes] NVARCHAR(500) NULL;
    PRINT 'Added: ScheduleEntries.Notes';
END
ELSE
    PRINT 'Skip:  ScheduleEntries.Notes already exists';
GO

-- ============================================================
PRINT '';
PRINT 'Safe schema update complete.';
PRINT 'No data was deleted or modified.';
PRINT 'You can now restart the application.';
-- ============================================================
