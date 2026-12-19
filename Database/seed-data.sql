-- =====================================================================
-- University Timetabling System — Seed Data
-- The application auto-seeds on first run; this script is only for
-- manual seeding or for re-seeding after a wipe. Initial administrator
-- password hashing (PBKDF2-SHA256) is handled by the application.
-- =====================================================================
USE UniversityTimetablingDb;
GO

-- Buildings
IF NOT EXISTS (SELECT 1 FROM Buildings)
BEGIN
    INSERT INTO Buildings (NameAr, NameEn, Code, FloorsCount, Location) VALUES
    (N'مبنى أ', N'Building A', N'A', 4, N'Main Campus'),
    (N'مبنى ب', N'Building B', N'B', 3, N'Main Campus'),
    (N'مبنى ج', N'Building C', N'C', 2, N'Science Campus');
END

-- Colleges
IF NOT EXISTS (SELECT 1 FROM Colleges)
BEGIN
    INSERT INTO Colleges (NameAr, NameEn, Code) VALUES
    (N'كلية الحاسبات والمعلومات', N'College of Computing', N'CC'),
    (N'كلية الهندسة', N'College of Engineering', N'ENG');
END

-- Time slots
IF NOT EXISTS (SELECT 1 FROM TimeSlots)
BEGIN
    INSERT INTO TimeSlots (Name, StartTime, EndTime, OrderIndex) VALUES
    (N'08:00 - 09:30', '08:00', '09:30', 1),
    (N'09:45 - 11:15', '09:45', '11:15', 2),
    (N'11:30 - 13:00', '11:30', '13:00', 3),
    (N'13:30 - 15:00', '13:30', '15:00', 4);
END

-- Current semester
IF NOT EXISTS (SELECT 1 FROM Semesters)
BEGIN
    INSERT INTO Semesters (NameAr, NameEn, Type, AcademicYear, StartDate, EndDate, Status, IsCurrent, IsActive)
    VALUES (N'الفصل الأول 2025/2026', N'Fall Semester 2025/2026', 0, N'2025/2026',
            '2025-09-01', '2026-01-15', 1, 1, 1);
END
GO
