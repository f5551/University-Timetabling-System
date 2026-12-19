using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Infrastructure.Data;

public static class SeedData
{
    public static async Task InitializeAsync(AppDbContext db)
    {
        if ((await db.Database.GetPendingMigrationsAsync()).Any() ||
            (await db.Database.GetAppliedMigrationsAsync()).Any())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        // Safe schema migration for databases that were created before v9
        await ApplySafeSchemaAdditionsAsync(db);

        if (!db.Users.Any())
        {
            var initialAdminPassword = Environment.GetEnvironmentVariable("UTS_ADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(initialAdminPassword))
                initialAdminPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
            var (hash, salt) = HashPassword(initialAdminPassword);
            db.Users.Add(new User
            {
                Username = "admin",
                FullName = "System Administrator",
                Email = "admin@university.edu",
                PasswordHash = hash,
                Salt = salt,
                Role = UserRole.SystemAdministrator,
                IsActive = true
            });
        }

        if (!db.Buildings.Any())
        {
            db.Buildings.AddRange(
                new Building { NameAr = "مبنى أ", NameEn = "Building A", Code = "A", FloorsCount = 4, Location = "Main Campus" },
                new Building { NameAr = "مبنى ب", NameEn = "Building B", Code = "B", FloorsCount = 3, Location = "Main Campus" },
                new Building { NameAr = "مبنى ج", NameEn = "Building C", Code = "C", FloorsCount = 2, Location = "Science Campus" }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Colleges.Any())
        {
            db.Colleges.AddRange(
                new College { NameAr = "كلية الحاسبات والمعلومات", NameEn = "College of Computing", Code = "CC" },
                new College { NameAr = "كلية الهندسة", NameEn = "College of Engineering", Code = "ENG" }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Departments.Any())
        {
            var cc = db.Colleges.First(c => c.Code == "CC");
            var eng = db.Colleges.First(c => c.Code == "ENG");
            db.Departments.AddRange(
                new Department { NameAr = "علوم الحاسب", NameEn = "Computer Science", Code = "CS", CollegeId = cc.Id },
                new Department { NameAr = "نظم المعلومات", NameEn = "Information Systems", Code = "IS", CollegeId = cc.Id },
                new Department { NameAr = "الهندسة الكهربائية", NameEn = "Electrical Engineering", Code = "EE", CollegeId = eng.Id }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Programs.Any())
        {
            var cs = db.Departments.First(d => d.Code == "CS");
            var ee = db.Departments.First(d => d.Code == "EE");
            db.Programs.AddRange(
                new Domain.Entities.Program { NameAr = "بكالوريوس علوم الحاسب", NameEn = "BSc Computer Science", Code = "BSc-CS", DepartmentId = cs.Id, DurationYears = 4 },
                new Domain.Entities.Program { NameAr = "بكالوريوس الهندسة الكهربائية", NameEn = "BSc Electrical Engineering", Code = "BSc-EE", DepartmentId = ee.Id, DurationYears = 5 }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Rooms.Any())
        {
            var bA = db.Buildings.First(b => b.Code == "A").Id;
            var bB = db.Buildings.First(b => b.Code == "B").Id;
            db.Rooms.AddRange(
                new Room { Name = "A101", Code = "A101", Capacity = 60, Type = RoomType.LectureHall, Building = "Building A", BuildingId = bA, Floor = 1, RoomNumber = "101", HasProjector = true },
                new Room { Name = "A201", Code = "A201", Capacity = 50, Type = RoomType.TutorialRoom, Building = "Building A", BuildingId = bA, Floor = 2, RoomNumber = "201" },
                new Room { Name = "B102 Lab", Code = "B102", Capacity = 30, Type = RoomType.ComputerLab, Building = "Building B", BuildingId = bB, Floor = 1, RoomNumber = "102", HasProjector = true, HasComputers = true }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Semesters.Any())
        {
            db.Semesters.Add(new Semester
            {
                NameAr = "الفصل الأول 2025/2026",
                NameEn = "Fall Semester 2025/2026",
                Type = SemesterType.Fall,
                AcademicYear = "2025/2026",
                StartDate = new DateTime(2025, 9, 1),
                EndDate = new DateTime(2026, 1, 15),
                Status = SemesterStatus.Current,
                IsCurrent = true,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        if (!db.TimeSlots.Any())
        {
            db.TimeSlots.AddRange(
                new TimeSlot { Name = "08:00 - 09:30", StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(9, 30, 0), OrderIndex = 1 },
                new TimeSlot { Name = "09:45 - 11:15", StartTime = new TimeSpan(9, 45, 0), EndTime = new TimeSpan(11, 15, 0), OrderIndex = 2 },
                new TimeSlot { Name = "11:30 - 13:00", StartTime = new TimeSpan(11, 30, 0), EndTime = new TimeSpan(13, 0, 0), OrderIndex = 3 },
                new TimeSlot { Name = "13:30 - 15:00", StartTime = new TimeSpan(13, 30, 0), EndTime = new TimeSpan(15, 0, 0), OrderIndex = 4 }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Courses.Any())
        {
            var cs = db.Programs.First(p => p.Code == "BSc-CS");
            var sem = db.Semesters.First();
            db.Courses.AddRange(
                new Course { NameAr = "مقدمة في البرمجة", NameEn = "Intro to Programming", Code = "CS101", CoursePrograms = new List<CourseProgram> { new CourseProgram { ProgramId = cs.Id } }, CourseSemesters = new List<CourseSemester> { new CourseSemester { SemesterId = sem.Id } }, Type = CourseType.Theory, RequiresProjector = true, SessionsPerWeek = 2, SessionDurationMinutes = 90 },
                new Course { NameAr = "هياكل البيانات", NameEn = "Data Structures", Code = "CS201", CoursePrograms = new List<CourseProgram> { new CourseProgram { ProgramId = cs.Id } }, CourseSemesters = new List<CourseSemester> { new CourseSemester { SemesterId = sem.Id } }, Type = CourseType.Practical, RequiresComputers = true, SessionsPerWeek = 2, LabSessionsPerWeek = 1, SessionDurationMinutes = 90 }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Instructors.Any())
        {
            var cs = db.Departments.First(d => d.Code == "CS").Id;
            db.Instructors.AddRange(
                new Instructor { NameAr = "د. أحمد محمد", NameEn = "Dr. Ahmed Mohamed", Code = "INS-001", Email = "ahmed@university.edu", Title = "Associate Professor", DepartmentId = cs, MaxHoursPerWeek = 18 },
                new Instructor { NameAr = "د. سارة خالد", NameEn = "Dr. Sarah Khaled", Code = "INS-002", Email = "sarah@university.edu", Title = "Assistant Professor", DepartmentId = cs, MaxHoursPerWeek = 16 }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Groups.Any())
        {
            var cs = db.Programs.First(p => p.Code == "BSc-CS").Id;
            var sem = db.Semesters.First().Id;
            db.Groups.AddRange(
                new Group { Name = "CS Year 1 - Section 1", Code = "CS-1-1", ProgramId = cs, SemesterId = sem, Year = 1, Section = 1, StudentsCount = 45 },
                new Group { Name = "CS Year 2 - Section 1", Code = "CS-2-1", ProgramId = cs, SemesterId = sem, Year = 2, Section = 1, StudentsCount = 40 }
            );
            await db.SaveChangesAsync();
        }

        await PermissionSeeder.SeedAsync(db);

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Safely adds new columns introduced in v9 to existing databases.
    /// Uses try/catch per column so a pre-existing column just skips silently.
    /// </summary>
    private static async Task ApplySafeSchemaAdditionsAsync(AppDbContext db)
    {
        var provider = db.Database.ProviderName ?? "";
        var isSqlServer = provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase);
        var isSqlite = provider.Contains("Sqlite", StringComparison.OrdinalIgnoreCase);

        if (isSqlServer)
        {
            // ── Missing tables (must run BEFORE column additions) ──
            var tableScripts = new[]
            {
                // ActivityLogs - ensure it exists
                @"IF OBJECT_ID(N'[ActivityLogs]', N'U') IS NULL
                  CREATE TABLE [ActivityLogs] (
                    [Id]                int            NOT NULL IDENTITY,
                    [UserId]            int            NULL,
                    [Username]          nvarchar(150)  NULL,
                    [UserRole]          nvarchar(100)  NULL,
                    [Action]            nvarchar(100)  NOT NULL,
                    [Category]          nvarchar(100)  NOT NULL,
                    [EntityName]        nvarchar(150)  NULL,
                    [EntityId]          int            NULL,
                    [EntityDisplayName] nvarchar(250)  NULL,
                    [Description]       nvarchar(max)  NULL,
                    [OldValues]         nvarchar(max)  NULL,
                    [NewValues]         nvarchar(max)  NULL,
                    [IpAddress]         nvarchar(100)  NULL,
                    [UserAgent]         nvarchar(max)  NULL,
                    [CreatedAt]         datetime2      NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_ActivityLogs] PRIMARY KEY ([Id])
                  );",

                // Buildings - added in a later release
                @"IF OBJECT_ID(N'[Buildings]', N'U') IS NULL
                  CREATE TABLE [Buildings] (
                    [Id]          int           NOT NULL IDENTITY,
                    [NameAr]      nvarchar(150) NOT NULL DEFAULT '',
                    [NameEn]      nvarchar(150) NOT NULL DEFAULT '',
                    [Code]        nvarchar(20)  NOT NULL DEFAULT '',
                    [FloorsCount] int           NOT NULL DEFAULT 1,
                    [Description] nvarchar(500) NULL,
                    [Location]    nvarchar(200) NULL,
                    [IsActive]    bit           NOT NULL DEFAULT 1,
                    [CreatedAt]   datetime2     NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT [PK_Buildings] PRIMARY KEY ([Id])
                  );",

                // CourseGroups - junction table between Courses ↔ Groups
                @"IF OBJECT_ID(N'[CourseGroups]', N'U') IS NULL
                  AND OBJECT_ID(N'[Courses]', N'U') IS NOT NULL
                  AND OBJECT_ID(N'[Groups]',  N'U') IS NOT NULL
                  BEGIN
                    CREATE TABLE [CourseGroups] (
                        [Id]       int NOT NULL IDENTITY,
                        [CourseId] int NOT NULL,
                        [GroupId]  int NOT NULL,
                        CONSTRAINT [PK_CourseGroups] PRIMARY KEY ([Id]),
                        CONSTRAINT [FK_CourseGroups_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Courses] ([Id]) ON DELETE CASCADE,
                        CONSTRAINT [FK_CourseGroups_Groups_GroupId]   FOREIGN KEY ([GroupId])  REFERENCES [Groups]  ([Id]) ON DELETE CASCADE
                    );
                    CREATE UNIQUE INDEX [IX_CourseGroups_CourseId_GroupId] ON [CourseGroups] ([CourseId], [GroupId]);
                    CREATE INDEX [IX_CourseGroups_GroupId] ON [CourseGroups] ([GroupId]);
                  END",

                // Notifications table
                @"IF OBJECT_ID(N'[Notifications]', N'U') IS NULL
                  BEGIN
                    CREATE TABLE [Notifications] (
                      [Id]        int            NOT NULL IDENTITY,
                      [UserId]    int            NOT NULL,
                      [Title]     nvarchar(150)  NOT NULL,
                      [Message]   nvarchar(500)  NULL,
                      [LinkUrl]   nvarchar(255)  NULL,
                      [IconClass] nvarchar(50)   NULL,
                      [IsRead]    bit            NOT NULL DEFAULT 0,
                      [CreatedAt] datetime2      NOT NULL DEFAULT GETUTCDATE(),
                      CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
                      CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
                    );
                    CREATE INDEX [IX_Notifications_UserId] ON [Notifications] ([UserId]);
                  END",
            };
            foreach (var sql in tableScripts)
            {
                try { await db.Database.ExecuteSqlRawAsync(sql); } catch { /* ignore - table exists or dependency missing */ }
            }

            var scripts = new[]
            {
                // ── ActivityLogs: previously missing columns ──
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='UserRole') ALTER TABLE ActivityLogs ADD UserRole NVARCHAR(100) NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='EntityName') ALTER TABLE ActivityLogs ADD EntityName NVARCHAR(150) NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='EntityId') ALTER TABLE ActivityLogs ADD EntityId INT NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='EntityDisplayName') ALTER TABLE ActivityLogs ADD EntityDisplayName NVARCHAR(250) NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='OldValues') ALTER TABLE ActivityLogs ADD OldValues NVARCHAR(MAX) NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='NewValues') ALTER TABLE ActivityLogs ADD NewValues NVARCHAR(MAX) NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='IpAddress') ALTER TABLE ActivityLogs ADD IpAddress NVARCHAR(100) NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ActivityLogs') AND name='UserAgent') ALTER TABLE ActivityLogs ADD UserAgent NVARCHAR(MAX) NULL",

                // ── Users: relations (v15) ──
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Users') AND name='CollegeId') ALTER TABLE Users ADD CollegeId INT NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Users') AND name='DepartmentId') ALTER TABLE Users ADD DepartmentId INT NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Users') AND name='ProgramId') ALTER TABLE Users ADD ProgramId INT NULL",

                // ── Timetables (v9) ──
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Timetables') AND name='ProgramId') ALTER TABLE Timetables ADD ProgramId INT NULL",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Timetables') AND name='AllowedDays') ALTER TABLE Timetables ADD AllowedDays NVARCHAR(300) NOT NULL DEFAULT 'Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday'",
                // ── ScheduleEntries (v9) ──
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ScheduleEntries') AND name='DurationMinutes') ALTER TABLE ScheduleEntries ADD DurationMinutes INT NOT NULL DEFAULT 90",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('ScheduleEntries') AND name='Notes') ALTER TABLE ScheduleEntries ADD Notes NVARCHAR(500) NULL",
                // ── Courses: scheduling fields (v9) ──
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Courses') AND name='SessionsPerWeek') ALTER TABLE Courses ADD SessionsPerWeek INT NOT NULL DEFAULT 1",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Courses') AND name='SessionDurationMinutes') ALTER TABLE Courses ADD SessionDurationMinutes INT NOT NULL DEFAULT 90",
                // ── Courses: previously missing columns ──
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Courses') AND name='StudyYear') ALTER TABLE Courses ADD StudyYear INT NOT NULL DEFAULT 1",
                "IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Courses') AND name='RequiredRoomType') ALTER TABLE Courses ADD RequiredRoomType INT NULL",
                @"IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('Courses') AND name='AssignedInstructorId')
                  BEGIN
                    ALTER TABLE Courses ADD AssignedInstructorId INT NULL;
                    IF OBJECT_ID('Instructors') IS NOT NULL AND NOT EXISTS(SELECT 1 FROM sys.foreign_keys WHERE name='FK_Courses_Instructors_AssignedInstructorId')
                      ALTER TABLE Courses ADD CONSTRAINT FK_Courses_Instructors_AssignedInstructorId FOREIGN KEY (AssignedInstructorId) REFERENCES Instructors(Id) ON DELETE SET NULL;
                  END",
            };
            foreach (var sql in scripts)
            {
                try { await db.Database.ExecuteSqlRawAsync(sql); } catch { /* ignore - column already exists or provider mismatch */ }
            }
        }
        else if (isSqlite)
        {
            // ── Missing tables (must run BEFORE column additions) ──
            var sqliteTables = new[]
            {
                @"CREATE TABLE IF NOT EXISTS ActivityLogs (
                    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId            INTEGER NULL,
                    Username          TEXT    NULL,
                    UserRole          TEXT    NULL,
                    Action            TEXT    NOT NULL,
                    Category          TEXT    NOT NULL,
                    EntityName        TEXT    NULL,
                    EntityId          INTEGER NULL,
                    EntityDisplayName TEXT    NULL,
                    Description       TEXT    NULL,
                    OldValues         TEXT    NULL,
                    NewValues         TEXT    NULL,
                    IpAddress         TEXT    NULL,
                    UserAgent         TEXT    NULL,
                    CreatedAt         TEXT    NOT NULL DEFAULT (datetime('now'))
                  )",
                @"CREATE TABLE IF NOT EXISTS Buildings (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    NameAr      TEXT    NOT NULL DEFAULT '',
                    NameEn      TEXT    NOT NULL DEFAULT '',
                    Code        TEXT    NOT NULL DEFAULT '',
                    FloorsCount INTEGER NOT NULL DEFAULT 1,
                    Description TEXT    NULL,
                    Location    TEXT    NULL,
                    IsActive    INTEGER NOT NULL DEFAULT 1,
                    CreatedAt   TEXT    NOT NULL DEFAULT (datetime('now'))
                  )",
                @"CREATE TABLE IF NOT EXISTS CourseGroups (
                    Id       INTEGER PRIMARY KEY AUTOINCREMENT,
                    CourseId INTEGER NOT NULL,
                    GroupId  INTEGER NOT NULL,
                    FOREIGN KEY (CourseId) REFERENCES Courses(Id) ON DELETE CASCADE,
                    FOREIGN KEY (GroupId)  REFERENCES Groups(Id)  ON DELETE CASCADE
                  )",
                @"CREATE UNIQUE INDEX IF NOT EXISTS IX_CourseGroups_CourseId_GroupId ON CourseGroups (CourseId, GroupId)",
                @"CREATE INDEX IF NOT EXISTS IX_CourseGroups_GroupId ON CourseGroups (GroupId)",
                
                @"CREATE TABLE IF NOT EXISTS Notifications (
                    Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId    INTEGER NOT NULL,
                    Title     TEXT    NOT NULL,
                    Message   TEXT    NULL,
                    LinkUrl   TEXT    NULL,
                    IconClass TEXT    NULL,
                    IsRead    INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT    NOT NULL DEFAULT (datetime('now')),
                    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
                  )",
                @"CREATE INDEX IF NOT EXISTS IX_Notifications_UserId ON Notifications (UserId)",
            };
            foreach (var sql in sqliteTables)
            {
                try { await db.Database.ExecuteSqlRawAsync(sql); } catch { /* ignore */ }
            }

            var columns = new (string table, string col, string def)[]
            {
                ("ActivityLogs",    "UserRole",              "TEXT NULL"),
                ("ActivityLogs",    "EntityName",            "TEXT NULL"),
                ("ActivityLogs",    "EntityId",              "INTEGER NULL"),
                ("ActivityLogs",    "EntityDisplayName",     "TEXT NULL"),
                ("ActivityLogs",    "OldValues",             "TEXT NULL"),
                ("ActivityLogs",    "NewValues",             "TEXT NULL"),
                ("ActivityLogs",    "IpAddress",             "TEXT NULL"),
                ("ActivityLogs",    "UserAgent",             "TEXT NULL"),
                ("Users",           "CollegeId",             "INTEGER NULL"),
                ("Users",           "DepartmentId",          "INTEGER NULL"),
                ("Users",           "ProgramId",             "INTEGER NULL"),
                ("Timetables",      "ProgramId",             "INTEGER NULL"),
                ("Timetables",      "AllowedDays",           "TEXT NOT NULL DEFAULT 'Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday'"),
                ("ScheduleEntries", "DurationMinutes",       "INTEGER NOT NULL DEFAULT 90"),
                ("ScheduleEntries", "Notes",                 "TEXT NULL"),
                ("Courses",         "SessionsPerWeek",       "INTEGER NOT NULL DEFAULT 1"),
                ("Courses",         "SessionDurationMinutes","INTEGER NOT NULL DEFAULT 90"),
                ("Courses",         "StudyYear",             "INTEGER NOT NULL DEFAULT 1"),
                ("Courses",         "RequiredRoomType",      "INTEGER NULL"),
                ("Courses",         "AssignedInstructorId",  "INTEGER NULL"),
            };
            foreach (var (tbl, col, def) in columns)
            {
#pragma warning disable EF1002 // Vulnerability to SQL injection
                try { await db.Database.ExecuteSqlRawAsync($"ALTER TABLE {tbl} ADD COLUMN {col} {def}"); } catch { /* column already exists */ }
#pragma warning restore EF1002
            }
        }
    }

    private const string Pbkdf2Prefix = "PBKDF2$";
    private const int Pbkdf2Iterations = 100_000;
    private const int Pbkdf2KeySize = 32;

    public static (string hash, string salt) HashPassword(string password)
    {
        var saltBytes = RandomNumberGenerator.GetBytes(16);
        var salt = Convert.ToBase64String(saltBytes);
        var hash = ComputeHash(password, salt);
        return (hash, salt);
    }

    public static string ComputeHash(string password, string salt)
    {
        byte[] saltBytes;
        try { saltBytes = Convert.FromBase64String(salt); }
        catch { saltBytes = Encoding.UTF8.GetBytes(salt); }

        var derived = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            saltBytes,
            Pbkdf2Iterations,
            HashAlgorithmName.SHA256,
            Pbkdf2KeySize);
        return $"{Pbkdf2Prefix}{Pbkdf2Iterations}${Convert.ToBase64String(derived)}";
    }

    public static bool VerifyPassword(string password, string hash, string salt)
    {
        if (string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(salt))
            return false;

        if (hash.StartsWith(Pbkdf2Prefix, StringComparison.Ordinal))
        {
            var parts = hash.Split('$');
            if (parts.Length != 3 || !int.TryParse(parts[1], out int iterations) || iterations <= 0)
                return false;

            byte[] saltBytes;
            try { saltBytes = Convert.FromBase64String(salt); }
            catch { saltBytes = Encoding.UTF8.GetBytes(salt); }

            byte[] expectedBytes;
            try { expectedBytes = Convert.FromBase64String(parts[2]); }
            catch { return false; }

            var actualBytes = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                saltBytes,
                iterations,
                HashAlgorithmName.SHA256,
                expectedBytes.Length);
            return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }

        // Legacy SHA-256 verification (constant-time) for existing accounts
        using var sha = SHA256.Create();
        var legacyBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt));
        byte[] storedBytes;
        try { storedBytes = Convert.FromBase64String(hash); }
        catch { return false; }
        return CryptographicOperations.FixedTimeEquals(legacyBytes, storedBytes);
    }
}
