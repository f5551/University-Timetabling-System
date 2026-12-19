using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class DashboardService : IDashboardService
{
    private readonly AppDbContext _db;
    public DashboardService(AppDbContext db) { _db = db; }

    public async Task<DashboardSummary> GetSummaryAsync()
    {
        var current = await _db.Semesters.FirstOrDefaultAsync(s => s.IsCurrent);
        var summary = new DashboardSummary
        {
            TotalColleges = await _db.Colleges.CountAsync(),
            TotalDepartments = await _db.Departments.CountAsync(),
            TotalPrograms = await _db.Programs.CountAsync(),
            TotalCourses = await _db.Courses.CountAsync(),
            TotalInstructors = await _db.Instructors.CountAsync(),
            TotalGroups = await _db.Groups.CountAsync(),
            TotalRooms = await _db.Rooms.CountAsync(),
            TotalSemesters = await _db.Semesters.CountAsync(),
            TotalTimetables = await _db.Timetables.CountAsync(),
            TotalConflicts = await _db.ScheduleEntries.CountAsync(e => e.HasConflict),
            CurrentSemesterName = current?.NameEn
        };

        var slotsCount = Math.Max(1, await _db.TimeSlots.CountAsync(t => t.IsActive));
        var availableHours = 5 * slotsCount;

        var roomLoads = await _db.ScheduleEntries
            .Include(e => e.Room)
            .GroupBy(e => new { e.RoomId, e.Room!.Code })
            .Select(g => new RoomLoadItem
            {
                Room = g.Key.Code,
                Hours = g.Count(),
                UtilizationPct = Math.Round(g.Count() * 100.0 / availableHours, 1)
            })
            .OrderByDescending(x => x.Hours)
            .Take(10)
            .ToListAsync();
        summary.RoomUtilization = roomLoads;

        var instructorLoads = await _db.ScheduleEntries
            .Include(e => e.Instructor)
            .GroupBy(e => new { e.InstructorId, e.Instructor!.NameEn })
            .Select(g => new InstructorLoadItem { Instructor = g.Key.NameEn, Hours = g.Count() })
            .OrderByDescending(x => x.Hours)
            .Take(10)
            .ToListAsync();
        summary.InstructorLoad = instructorLoads;

        return summary;
    }
}
