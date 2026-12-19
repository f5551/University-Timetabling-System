using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

internal static class ReportHelpers
{
    public static EntityReportSummary BuildSummary(List<EntityReportRow> rows, Dictionary<string, int>? extras = null)
    {
        return new EntityReportSummary
        {
            Total = rows.Count,
            Active = rows.Count(r => r.IsActive),
            WithIssues = rows.Count(r => r.IssuesCount > 0 || r.ConflictsCount > 0),
            AvgCompletion = rows.Any() ? (int)Math.Round(rows.Average(r => r.CompletionPct)) : 0,
            Rows = rows,
            Extras = extras ?? new()
        };
    }

    public static string ComputeStatus(bool isActive, int conflicts, int issues, int completionPct, int required)
    {
        if (!isActive) return "Inactive";
        if (issues > 0 && completionPct == 0) return "Needs Data";
        if (conflicts > 0) return "Has Conflicts";
        if (required > 0 && completionPct < 100) return "Incomplete Schedule";
        return "Ready";
    }
}

// ============== Colleges ==============
public class CollegeReportService : ICollegeReportService
{
    private readonly AppDbContext _db;
    public CollegeReportService(AppDbContext db) { _db = db; }

    public async Task<EntityReportSummary> GetReportAsync()
    {
        var rows = await BuildAsync(null);
        return ReportHelpers.BuildSummary(rows);
    }

    public async Task<EntityReportRow?> GetByIdAsync(int id) => (await BuildAsync(id)).FirstOrDefault();

    private async Task<List<EntityReportRow>> BuildAsync(int? id)
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        var colleges = await _db.Colleges.AsNoTracking().Where(c => id == null || c.Id == id).ToListAsync();
        var depts = await _db.Departments.AsNoTracking().ToListAsync();
        var programs = await _db.Programs.AsNoTracking().ToListAsync();
        var courses = await _db.Courses.AsNoTracking().Include(c => c.CourseInstructors).Include(c => c.CoursePrograms).Include(c => c.CourseGroups).Include(c => c.CourseSemesters).Where(c => current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id)).ToListAsync();
        var groups = await _db.Groups.AsNoTracking().Where(g => current == null || g.SemesterId == current.Id).ToListAsync();
        var instructors = await _db.Instructors.AsNoTracking().ToListAsync();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var rows = new List<EntityReportRow>();
        foreach (var c in colleges)
        {
            var deptIds = depts.Where(d => d.CollegeId == c.Id).Select(d => d.Id).ToList();
            var progIds = programs.Where(p => p.DepartmentId.HasValue && deptIds.Contains(p.DepartmentId.Value)).Select(p => p.Id).ToList();
            var collegeCourses = courses.Where(co => co.CoursePrograms.Any(cp => progIds.Contains(cp.ProgramId))).ToList();
            var collegeGroups = groups.Where(g => g.ProgramId.HasValue && progIds.Contains(g.ProgramId.Value)).ToList();
            var courseIds = collegeCourses.Select(co => co.Id).ToList();
            var collegeEntries = entries.Where(e => courseIds.Contains(e.CourseId)).ToList();
            var required = collegeCourses.Sum(co => Math.Max(1, co.SessionsPerWeek) * Math.Max(1, co.CourseGroups.Count == 0 ? 1 : co.CourseGroups.Count));
            var scheduled = collegeEntries.Count;
            var pct = required > 0 ? Math.Min(100, (int)Math.Round(scheduled * 100.0 / required)) : 0;
            var conflicts = collegeEntries.Count(e => e.HasConflict);
            var issues = new List<string>();
            if (deptIds.Count == 0) issues.Add("No departments");
            var missingInstCount = collegeCourses.Count(co => co.AssignedInstructorId == null && !co.CourseInstructors.Any());
            if (missingInstCount > 0) issues.Add($"{missingInstCount} courses without instructor");
            if (collegeGroups.Count(g => g.StudentsCount <= 0) > 0) issues.Add("Groups missing student count");
            var canDelete = deptIds.Count == 0;

            rows.Add(new EntityReportRow
            {
                Id = c.Id, Code = c.Code, NameEn = c.NameEn, NameAr = c.NameAr,
                DepartmentsCount = deptIds.Count,
                ProgramsCount = progIds.Count,
                CoursesCount = collegeCourses.Count,
                InstructorsCount = instructors.Count(i => i.Department != null && deptIds.Contains(i.Department.Id) || (i.DepartmentId.HasValue && deptIds.Contains(i.DepartmentId.Value))),
                GroupsCount = collegeGroups.Count,
                RequiredSessions = required,
                ScheduledSessions = scheduled,
                UnscheduledSessions = Math.Max(0, required - scheduled),
                CompletionPct = pct,
                ConflictsCount = conflicts,
                IssuesCount = issues.Count,
                Status = ReportHelpers.ComputeStatus(c.IsActive, conflicts, issues.Count, pct, required),
                IsActive = c.IsActive,
                CanDelete = canDelete,
                Issues = issues
            });
        }
        return rows;
    }
}

// ============== Departments ==============
public class DepartmentReportService : IDepartmentReportService
{
    private readonly AppDbContext _db;
    public DepartmentReportService(AppDbContext db) { _db = db; }

    public async Task<EntityReportSummary> GetReportAsync() => ReportHelpers.BuildSummary(await BuildAsync(null));
    public async Task<EntityReportRow?> GetByIdAsync(int id) => (await BuildAsync(id)).FirstOrDefault();

    private async Task<List<EntityReportRow>> BuildAsync(int? id)
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        var depts = await _db.Departments.AsNoTracking().Include(d => d.College).Where(d => id == null || d.Id == id).ToListAsync();
        var programs = await _db.Programs.AsNoTracking().ToListAsync();
        var courses = await _db.Courses.AsNoTracking().Include(c => c.CourseInstructors).Include(c => c.CoursePrograms).Include(c => c.CourseGroups).Include(c => c.CourseSemesters).Where(c => current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id)).ToListAsync();
        var groups = await _db.Groups.AsNoTracking().Where(g => current == null || g.SemesterId == current.Id).ToListAsync();
        var instructors = await _db.Instructors.AsNoTracking().ToListAsync();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var rows = new List<EntityReportRow>();
        foreach (var d in depts)
        {
            var progIds = programs.Where(p => p.DepartmentId == d.Id).Select(p => p.Id).ToList();
            var dCourses = courses.Where(c => c.CoursePrograms.Any(cp => progIds.Contains(cp.ProgramId))).ToList();
            var dGroups = groups.Where(g => g.ProgramId.HasValue && progIds.Contains(g.ProgramId.Value)).ToList();
            var courseIds = dCourses.Select(c => c.Id).ToList();
            var dEntries = entries.Where(e => courseIds.Contains(e.CourseId)).ToList();
            var required = dCourses.Sum(c => Math.Max(1, c.SessionsPerWeek) * Math.Max(1, c.CourseGroups.Count == 0 ? 1 : c.CourseGroups.Count));
            var scheduled = dEntries.Count;
            var pct = required > 0 ? Math.Min(100, (int)Math.Round(scheduled * 100.0 / required)) : 0;
            var conflicts = dEntries.Count(e => e.HasConflict);
            var issues = new List<string>();
            if (progIds.Count == 0) issues.Add("No programs");
            var missingDeptInstCount = dCourses.Count(c => c.AssignedInstructorId == null && !c.CourseInstructors.Any());
            if (missingDeptInstCount > 0) issues.Add($"{missingDeptInstCount} courses without instructor");
            var canDelete = progIds.Count == 0;
            rows.Add(new EntityReportRow
            {
                Id = d.Id, Code = d.Code, NameEn = d.NameEn, NameAr = d.NameAr,
                ParentEn = d.College?.NameEn ?? "-", ParentAr = d.College?.NameAr ?? "-",
                ProgramsCount = progIds.Count,
                CoursesCount = dCourses.Count,
                InstructorsCount = instructors.Count(i => i.DepartmentId == d.Id),
                GroupsCount = dGroups.Count,
                RequiredSessions = required,
                ScheduledSessions = scheduled,
                UnscheduledSessions = Math.Max(0, required - scheduled),
                CompletionPct = pct,
                ConflictsCount = conflicts,
                IssuesCount = issues.Count,
                Status = ReportHelpers.ComputeStatus(d.IsActive, conflicts, issues.Count, pct, required),
                IsActive = d.IsActive, CanDelete = canDelete, Issues = issues
            });
        }
        return rows;
    }
}

// ============== Programs ==============
public class ProgramReportService : IProgramReportService
{
    private readonly AppDbContext _db;
    public ProgramReportService(AppDbContext db) { _db = db; }

    public async Task<EntityReportSummary> GetReportAsync() => ReportHelpers.BuildSummary(await BuildAsync(null));
    public async Task<EntityReportRow?> GetByIdAsync(int id) => (await BuildAsync(id)).FirstOrDefault();

    private async Task<List<EntityReportRow>> BuildAsync(int? id)
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        var programs = await _db.Programs.AsNoTracking().Include(p => p.Department).ThenInclude(d => d!.College).Where(p => id == null || p.Id == id).ToListAsync();
        var courses = await _db.Courses.AsNoTracking().Include(c => c.CourseColleges).Include(c => c.CourseDepartments).Include(c => c.CoursePrograms).Include(c => c.CourseGroups).Include(c => c.CourseSemesters).Where(c => current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id)).ToListAsync();
        var groups = await _db.Groups.AsNoTracking().Where(g => current == null || g.SemesterId == current.Id).ToListAsync();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var rows = new List<EntityReportRow>();
        foreach (var p in programs)
        {
            var pCourses = courses.Where(c => c.CoursePrograms.Any(cp => cp.ProgramId == p.Id)).ToList();
            var pGroups = groups.Where(g => g.ProgramId == p.Id).ToList();
            var courseIds = pCourses.Select(c => c.Id).ToList();
            var pEntries = entries.Where(e => courseIds.Contains(e.CourseId)).ToList();
            var required = pCourses.Sum(c => Math.Max(1, c.SessionsPerWeek) * Math.Max(1, c.CourseGroups.Count == 0 ? 1 : c.CourseGroups.Count));
            var scheduled = pEntries.Count;
            var pct = required > 0 ? Math.Min(100, (int)Math.Round(scheduled * 100.0 / required)) : 0;
            var conflicts = pEntries.Count(e => e.HasConflict);
            var issues = new List<string>();
            if (pCourses.Count == 0) issues.Add("No courses");
            if (pGroups.Count == 0) issues.Add("No student groups");
            var canDelete = pCourses.Count == 0 && pGroups.Count == 0;
            rows.Add(new EntityReportRow
            {
                Id = p.Id, Code = p.Code, NameEn = p.NameEn, NameAr = p.NameAr,
                ParentEn = p.Department?.College?.NameEn ?? "-",
                SubParentEn = p.Department?.NameEn ?? "-",
                CoursesCount = pCourses.Count,
                GroupsCount = pGroups.Count,
                RequiredSessions = required, ScheduledSessions = scheduled,
                UnscheduledSessions = Math.Max(0, required - scheduled),
                CompletionPct = pct, ConflictsCount = conflicts, IssuesCount = issues.Count,
                Status = ReportHelpers.ComputeStatus(p.IsActive, conflicts, issues.Count, pct, required),
                IsActive = p.IsActive, CanDelete = canDelete, Issues = issues,
                Extras = new() { ["Years"] = p.DurationYears.ToString() }
            });
        }
        return rows;
    }
}

// ============== Courses ==============
public class CourseReportService : ICourseReportService
{
    private readonly AppDbContext _db;
    public CourseReportService(AppDbContext db) { _db = db; }

    public async Task<EntityReportSummary> GetReportAsync()
    {
        var rows = await BuildAsync(null);
        var sum = ReportHelpers.BuildSummary(rows);
        sum.Extras["Ready"] = rows.Count(r => r.Status == "Ready");
        sum.Extras["MissingData"] = rows.Count(r => r.Status == "Needs Data" || r.Issues.Any());
        sum.Extras["WithoutInstructor"] = rows.Count(r => r.Issues.Any(i => i.Contains("instructor", StringComparison.OrdinalIgnoreCase)));
        sum.Extras["WithoutGroups"] = rows.Count(r => r.Issues.Any(i => i.Contains("group", StringComparison.OrdinalIgnoreCase)));
        sum.Extras["Unscheduled"] = rows.Count(r => r.UnscheduledSessions > 0);
        return sum;
    }
    public async Task<EntityReportRow?> GetByIdAsync(int id) => (await BuildAsync(id)).FirstOrDefault();

    private async Task<List<EntityReportRow>> BuildAsync(int? id)
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        var courses = await _db.Courses.AsNoTracking()
            .Include(c => c.CoursePrograms).ThenInclude(cp => cp.Program).ThenInclude(p => p!.Department).ThenInclude(d => d!.College)
            .Include(c => c.AssignedInstructor)
            .Include(c => c.CourseInstructors).ThenInclude(ci => ci.Instructor)
            .Include(c => c.CourseSemesters).ThenInclude(cs => cs.Semester)
            .Include(c => c.CourseGroups).ThenInclude(cg => cg.Group)
            .Where(c => (id == null || c.Id == id) && (current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id) || id != null))
            .ToListAsync();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var rows = new List<EntityReportRow>();
        foreach (var c in courses)
        {
            var ce = entries.Where(e => e.CourseId == c.Id).ToList();
            var groupCount = Math.Max(1, c.CourseGroups.Count == 0 ? 1 : c.CourseGroups.Count);
            var required = (Math.Max(1, c.SessionsPerWeek) + Math.Max(0, c.LabSessionsPerWeek)) * groupCount;
            var scheduled = ce.Count;
            var pct = required > 0 ? Math.Min(100, (int)Math.Round(scheduled * 100.0 / required)) : 0;
            var conflicts = ce.Count(e => e.HasConflict);
            var issues = new List<string>();
            var hasInstructors = c.CourseInstructors.Any() || c.AssignedInstructorId != null;
            if (!hasInstructors) issues.Add("Missing instructor");
            if (!c.CourseGroups.Any()) issues.Add("Missing groups");
            if (c.SessionsPerWeek <= 0) issues.Add("Sessions/week not set");
            if (c.SessionDurationMinutes <= 0) issues.Add("Duration not set");
            string status =
                !c.IsActive ? "Inactive"
                : !hasInstructors ? "Missing Instructor"
                : !c.CourseGroups.Any() ? "Missing Groups"
                : conflicts > 0 ? "Has Conflicts"
                : required > 0 && scheduled == 0 ? "Unscheduled"
                : pct < 100 ? "Incomplete Schedule"
                : issues.Any() ? "Missing Data" : "Ready";

            var progNames = c.CoursePrograms.Select(cp => cp.Program?.NameEn).Where(n => n != null).ToList();
            var deptNames = c.CoursePrograms.Select(cp => cp.Program?.Department?.NameEn).Where(n => n != null).Distinct().ToList();
            var colNames = c.CoursePrograms.Select(cp => cp.Program?.Department?.College?.NameEn).Where(n => n != null).Distinct().ToList();
            var instNames = c.AssignedInstructor != null ? new List<string> { c.AssignedInstructor.NameEn } : new List<string>();

            rows.Add(new EntityReportRow
            {
                Id = c.Id, Code = c.Code, NameEn = c.NameEn, NameAr = c.NameAr,
                ParentEn = colNames.Any() ? string.Join(", ", colNames) : "-",
                SubParentEn = progNames.Any() ? string.Join(", ", progNames) : "-",
                GroupsCount = c.CourseGroups.Count,
                RequiredSessions = required, ScheduledSessions = scheduled,
                UnscheduledSessions = Math.Max(0, required - scheduled),
                CompletionPct = pct, ConflictsCount = conflicts, IssuesCount = issues.Count,
                Status = status, IsActive = c.IsActive,
                CanDelete = ce.Count == 0,
                Issues = issues,
                Extras = new()
                {
                    ["Type"] = c.Type.ToString(),
                    ["LectureHours"] = c.LectureHours.ToString(),
                    ["TutorialHours"] = c.TutorialHours.ToString(),
                    ["LabHours"] = c.LabHours.ToString(),
                    ["LabSessions"] = c.LabSessionsPerWeek.ToString(),
                    ["StudyYear"] = "-",
                    ["Semester"] = c.CourseSemesters.Any() ? string.Join(", ", c.CourseSemesters.Select(cs => cs.Semester?.NameEn)) : "-",
                    ["Department"] = deptNames.Any() ? string.Join(", ", deptNames) : "-",
                    ["Instructor"] = instNames.Any() ? string.Join(", ", instNames) : "Not assigned",
                    ["SessionsPerWeek"] = c.SessionsPerWeek.ToString(),
                    ["DurationMin"] = c.SessionDurationMinutes.ToString(),
                    ["TheoryRoomType"] = c.RequiredRoomType?.ToString() ?? "-",
                    ["PracticalRoomType"] = c.PracticalRoomType?.ToString() ?? "-",
                    ["RequiredRoomType"] = c.RequiredRoomType?.ToString() ?? "Any",
                    ["CourseInstructorsJson"] = System.Text.Json.JsonSerializer.Serialize(c.CourseInstructors.Select(ci => new 
                    {
                        ci.InstructorId,
                        NameEn = ci.Instructor?.NameEn,
                        Code = ci.Instructor?.Code,
                        SessionType = ci.SessionType.ToString(),
                        ci.IsPrimary,
                        IsActive = ci.Instructor?.IsActive ?? false
                    })),
                    ["AssignedInstructorId"] = c.AssignedInstructorId?.ToString() ?? ""
                }
            });
        }
        return rows;
    }
}

// ============== Instructors ==============
public class InstructorReportService : IInstructorReportService
{
    private readonly AppDbContext _db;
    public InstructorReportService(AppDbContext db) { _db = db; }

    public async Task<EntityReportSummary> GetReportAsync()
    {
        var rows = await BuildAsync(null);
        var sum = ReportHelpers.BuildSummary(rows);
        sum.Extras["Ready"] = rows.Count(r => r.Status == "Ready");
        sum.Extras["MissingAvailability"] = rows.Count(r => r.Status == "Missing Availability");
        sum.Extras["Overloaded"] = rows.Count(r => r.Status == "Overloaded");
        sum.Extras["NoCourses"] = rows.Count(r => r.Status == "No Courses");
        sum.Extras["WithConflicts"] = rows.Count(r => r.ConflictsCount > 0);
        return sum;
    }
    public async Task<EntityReportRow?> GetByIdAsync(int id) => (await BuildAsync(id)).FirstOrDefault();

    private async Task<List<EntityReportRow>> BuildAsync(int? id)
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        var instructors = await _db.Instructors.AsNoTracking()
            .Include(i => i.Department).Include(i => i.Availability)
            .Where(i => id == null || i.Id == id).ToListAsync();
        var courses = await _db.Courses.AsNoTracking().Include(c => c.CourseInstructors).Include(c => c.CourseSemesters).Where(c => current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id)).ToListAsync();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var rows = new List<EntityReportRow>();
        foreach (var i in instructors)
        {
            var assigned = courses.Where(c => c.AssignedInstructorId == i.Id || c.CourseInstructors.Any(ci => ci.InstructorId == i.Id)).ToList();
            var ie = entries.Where(e => e.InstructorId == i.Id).ToList();
            var load = (int)Math.Round(ie.Sum(e => e.DurationMinutes > 0 ? e.DurationMinutes : 90) / 60.0);
            var conflicts = ie.Count(e => e.HasConflict);
            var hasAvail = i.Availability.Any(a => a.IsAvailable);
            var issues = new List<string>();
            if (!hasAvail) issues.Add("Missing availability");
            if (i.MaxHoursPerWeek <= 0) issues.Add("Max load not set");
            if (assigned.Count == 0) issues.Add("No assigned courses");
            string status = !i.IsActive ? "Inactive"
                : !hasAvail ? "Missing Availability"
                : assigned.Count == 0 ? "No Courses"
                : (i.MaxHoursPerWeek > 0 && load > i.MaxHoursPerWeek) ? "Overloaded"
                : conflicts > 0 ? "Has Conflicts"
                : "Ready";
            rows.Add(new EntityReportRow
            {
                Id = i.Id, Code = i.Code, NameEn = i.NameEn, NameAr = i.NameAr,
                ParentEn = i.Department?.NameEn ?? "-",
                CoursesCount = assigned.Count,
                RequiredSessions = i.MaxHoursPerWeek, ScheduledSessions = load,
                CompletionPct = i.MaxHoursPerWeek > 0 ? Math.Min(100, (int)Math.Round(load * 100.0 / i.MaxHoursPerWeek)) : 0,
                ConflictsCount = conflicts, IssuesCount = issues.Count,
                Status = status, IsActive = i.IsActive,
                CanDelete = ie.Count == 0,
                Issues = issues,
                Extras = new()
                {
                    ["Rank"] = i.AcademicQualification?.ToString() ?? "-",
                    ["Email"] = i.Email ?? "-",
                    ["WeeklyLoad"] = load.ToString(),
                    ["MaxLoad"] = i.MaxHoursPerWeek.ToString(),
                    ["AvailableSlots"] = i.Availability.Count(a => a.IsAvailable).ToString(),
                    ["ProfileStatus"] = i.ProfileStatus.ToString(),
                    ["HasAccount"] = (i.UserId.HasValue).ToString().ToLower()
                }
            });
        }
        return rows;
    }
}

// ============== Student Groups ==============
public class StudentGroupReportService : IStudentGroupReportService
{
    private readonly AppDbContext _db;
    public StudentGroupReportService(AppDbContext db) { _db = db; }

    public async Task<EntityReportSummary> GetReportAsync()
    {
        var rows = await BuildAsync(null);
        var sum = ReportHelpers.BuildSummary(rows);
        sum.Extras["Ready"] = rows.Count(r => r.Status == "Ready");
        sum.Extras["Unscheduled"] = rows.Count(r => r.Status == "Unscheduled");
        sum.Extras["WithConflicts"] = rows.Count(r => r.ConflictsCount > 0);
        sum.Extras["AvgWeeklyLoad"] = rows.Any() ? (int)Math.Round(rows.Average(r => r.ScheduledSessions)) : 0;
        return sum;
    }
    public async Task<EntityReportRow?> GetByIdAsync(int id) => (await BuildAsync(id)).FirstOrDefault();

    private async Task<List<EntityReportRow>> BuildAsync(int? id)
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        var groups = await _db.Groups.AsNoTracking()
            .Include(g => g.Program).ThenInclude(p => p!.Department).ThenInclude(d => d!.College)
            .Include(g => g.Semester)
            .Where(g => (id == null || g.Id == id) && (current == null || g.SemesterId == current.Id || id != null))
            .ToListAsync();
        var courses = await _db.Courses.AsNoTracking().Include(c => c.CourseGroups).Include(c => c.CourseSemesters).Where(c => current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id)).ToListAsync();
        var slots = await _db.TimeSlots.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.OrderIndex).ToListAsync();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
        var lockedGroupIds = await _db.TimetableGroupSnapshots.AsNoTracking()
            .Include(s => s.Timetable)
            .Where(s => s.Timetable != null && resourceHoldingStatuses.Contains(s.Timetable.Status))
            .Select(s => s.StudentGroupId)
            .Distinct()
            .ToListAsync();

        var rows = new List<EntityReportRow>();
        foreach (var g in groups)
        {
            var ge = entries.Where(e => e.GroupId == g.Id).ToList();
            var weekly = ge.Count;
            var conflicts = ge.Count(e => e.HasConflict);
            var groupCourses = courses.Where(c => c.CourseGroups.Any(cg => cg.GroupId == g.Id)).ToList();
            var required = groupCourses.Sum(c => Math.Max(1, c.SessionsPerWeek));
            var pct = required > 0 ? Math.Min(100, (int)Math.Round(weekly * 100.0 / required)) : 0;
            var gaps = 0;
            foreach (var d in ge.Select(e => e.Day).Distinct())
            {
                var idxs = ge.Where(e => e.Day == d).Select(e => slots.FindIndex(s => s.Id == e.TimeSlotId)).Where(i => i >= 0).OrderBy(i => i).ToList();
                for (int i = 1; i < idxs.Count(); i++) gaps += Math.Max(0, idxs[i] - idxs[i - 1] - 1);
            }
            var issues = new List<string>();
            if (g.StudentsCount <= 0) issues.Add("Missing student count");
            if (groupCourses.Count() == 0) issues.Add("No courses");
            string status = !g.IsActive ? "Inactive"
                : g.StudentsCount <= 0 ? "Missing Data"
                : groupCourses.Count() == 0 ? "No Courses"
                : weekly == 0 && required > 0 ? "Unscheduled"
                : conflicts > 0 ? "Has Conflicts"
                : weekly > 25 ? "Heavy Load"
                : gaps > 3 ? "Has Gaps"
                : pct < 100 ? "Incomplete Schedule" : "Ready";

            rows.Add(new EntityReportRow
            {
                Id = g.Id, Code = g.Code, NameEn = g.Name, NameAr = g.Name,
                ParentEn = g.Program?.Department?.College?.NameEn ?? "-",
                SubParentEn = g.Program?.NameEn ?? "-",
                CoursesCount = groupCourses.Count,
                RequiredSessions = required, ScheduledSessions = weekly,
                UnscheduledSessions = Math.Max(0, required - weekly),
                CompletionPct = pct, ConflictsCount = conflicts, IssuesCount = issues.Count,
                Status = status, IsActive = g.IsActive,
                CanDelete = ge.Count == 0,
                Issues = issues,
                Extras = new()
                {
                    ["StudyYear"] = g.Year.ToString(),
                    ["Section"] = g.Section.ToString(),
                    ["Size"] = g.StudentsCount.ToString(),
                    ["Department"] = g.Program?.Department?.NameEn ?? "-",
                    ["Semester"] = g.Semester?.NameEn ?? "-",
                    ["Gaps"] = gaps.ToString(),
                    ["WeeklyLoad"] = weekly.ToString(), ["IsLocked"] = lockedGroupIds.Contains(g.Id) ? "true" : "false",
                    ["IsLocked"] = lockedGroupIds.Contains(g.Id) ? "true" : "false"
                }
            });
        }
        return rows;
    }
}
