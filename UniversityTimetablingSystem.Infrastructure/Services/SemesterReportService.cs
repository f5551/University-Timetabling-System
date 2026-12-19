using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class SemesterReportService : ISemesterReportService
{
    private readonly AppDbContext _db;
    public SemesterReportService(AppDbContext db) { _db = db; }

    public async Task<List<SemesterReport>> GetAllAsync()
    {
        var semesters = await _db.Semesters.AsNoTracking().ToListAsync();
        var result = new List<SemesterReport>();
        foreach (var s in semesters) result.Add(await BuildReportAsync(s.Id));
        return result.OrderByDescending(r => r.IsCurrent).ThenByDescending(r => r.StartDate).ToList();
    }

    public async Task<SemesterReport?> GetByIdAsync(int id)
    {
        var s = await _db.Semesters.FindAsync(id);
        if (s == null) return null;
        return await BuildReportAsync(id);
    }

    public async Task SetCurrentAsync(int id)
    {
        var all = await _db.Semesters.ToListAsync();
        if (!all.Any(s => s.Id == id)) return;
        foreach (var s in all)
        {
            s.IsCurrent = s.Id == id;
            if (s.Id == id) s.Status = SemesterStatus.Current;
            else if (s.Status == SemesterStatus.Current) s.Status = SemesterStatus.Upcoming;
        }
        await _db.SaveChangesAsync();
    }

    private async Task<SemesterReport> BuildReportAsync(int id)
    {
        var s = await _db.Semesters.FirstAsync(x => x.Id == id);
        var coursesCount = await _db.Courses.CountAsync(c => !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == id));
        var groupsCount = await _db.Groups.CountAsync(g => g.SemesterId == id);
        var timetables = await _db.Timetables.Where(t => t.SemesterId == id).ToListAsync();
        var ttIds = timetables.Select(t => t.Id).ToList();
        var entries = await _db.ScheduleEntries.Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();

        var requiredSessions = await _db.Courses.Where(c => !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == id))
            .SumAsync(c => c.LectureHours + c.LabHours);
        var scheduledSessions = entries.Count;
        var completionPct = requiredSessions > 0
            ? Math.Min(100, (int)Math.Round(scheduledSessions * 100.0 / requiredSessions))
            : 0;
        var conflicts = entries.Count(e => e.HasConflict);

        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(s.AcademicYear)) issues.Add("Missing Academic Year");
        if (s.EndDate <= s.StartDate) issues.Add("Invalid Date Range");
        if (coursesCount == 0) issues.Add("No Courses linked");
        if (groupsCount == 0) issues.Add("No Student Groups linked");
        if (timetables.Count == 0) issues.Add("No Timetable generated");
        if (requiredSessions > 0 && scheduledSessions < requiredSessions) issues.Add($"Unscheduled sessions: {requiredSessions - scheduledSessions}");
        if (conflicts > 0) issues.Add($"Conflicts: {conflicts}");
        if (!s.IsCurrent && s.Status == SemesterStatus.Current) issues.Add("Marked Current but flag missing");

        return new SemesterReport
        {
            Id = s.Id,
            NameEn = s.NameEn,
            NameAr = s.NameAr,
            AcademicYear = s.AcademicYear,
            Type = s.Type.ToString(),
            Status = s.Status.ToString(),
            IsCurrent = s.IsCurrent,
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            DurationDays = (int)Math.Max(0, (s.EndDate - s.StartDate).TotalDays),
            CoursesCount = coursesCount,
            GroupsCount = groupsCount,
            TimetablesCount = timetables.Count,
            RequiredSessions = requiredSessions,
            ScheduledSessions = scheduledSessions,
            CompletionPct = completionPct,
            ConflictsCount = conflicts,
            Issues = issues
        };
    }
}
