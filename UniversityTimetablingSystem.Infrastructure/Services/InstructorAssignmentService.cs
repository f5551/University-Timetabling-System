using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services
{
    public class InstructorAssignmentService : IInstructorAssignmentService
    {
        private readonly AppDbContext _db;

        public InstructorAssignmentService(AppDbContext db)
        {
            _db = db;
        }

        private async Task<int> GetEffectiveSemesterIdAsync(int? semesterId)
        {
            if (semesterId.HasValue && semesterId.Value > 0)
            {
                return semesterId.Value;
            }

            var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
            return current?.Id ?? 0;
        }

        public async Task<List<Course>> GetOfficialAssignedCoursesAsync(int instructorId, int? semesterId = null)
        {
            var semId = await GetEffectiveSemesterIdAsync(semesterId);
            if (semId == 0) return new List<Course>();

            return await _db.Courses
                .AsNoTracking()
                .Include(c => c.CoursePrograms).ThenInclude(cp => cp.Program)
                .Include(c => c.CourseGroups).ThenInclude(cg => cg.Group)
                .Include(c => c.CourseInstructors)
                .Where(c => c.CourseInstructors.Any(ci => ci.InstructorId == instructorId) && (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == semId)))
                .Distinct()
                .ToListAsync();
        }

        public async Task<List<Course>> GetInstructorCourseSelectionsAsync(int instructorId, int? semesterId = null)
        {
            var semId = await GetEffectiveSemesterIdAsync(semesterId);
            if (semId == 0) return new List<Course>();

            // Get from CourseInstructors join table
            var joinCourseIds = await _db.CourseInstructors
                .AsNoTracking()
                .Where(ci => ci.InstructorId == instructorId)
                .Select(ci => ci.CourseId)
                .ToListAsync();

            // Get from InstructorProfileSubmission
            var sub = await _db.InstructorProfileSubmissions
                .AsNoTracking()
                .Where(s => s.InstructorId == instructorId && s.SemesterId == semId)
                .OrderByDescending(s => s.SubmittedAt)
                .FirstOrDefaultAsync();

            var subCourseIds = new List<int>();
            if (sub != null && !string.IsNullOrEmpty(sub.CourseIdsJson))
            {
                try
                {
                    subCourseIds = JsonSerializer.Deserialize<List<int>>(sub.CourseIdsJson) ?? new List<int>();
                }
                catch
                {
                    // Ignore deserialization issues
                }
            }

            // Combine both sources and load distinct courses
            var allIds = joinCourseIds.Union(subCourseIds).Distinct().ToList();

            if (!allIds.Any()) return new List<Course>();

            return await _db.Courses
                .AsNoTracking()
                .Include(c => c.CoursePrograms).ThenInclude(cp => cp.Program)
                .Include(c => c.CourseGroups).ThenInclude(cg => cg.Group)
                .Where(c => allIds.Contains(c.Id) && (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == semId)))
                .Distinct()
                .ToListAsync();
        }

        public async Task<List<Course>> GetScheduledCoursesAsync(int instructorId, int? semesterId = null)
        {
            var semId = await GetEffectiveSemesterIdAsync(semesterId);
            if (semId == 0) return new List<Course>();

            var ttIds = await _db.Timetables
                .AsNoTracking()
                .Where(t => t.SemesterId == semId)
                .Select(t => t.Id)
                .ToListAsync();

            if (!ttIds.Any()) return new List<Course>();

            var courseIds = await _db.ScheduleEntries
                .AsNoTracking()
                .Where(e => e.InstructorId == instructorId && ttIds.Contains(e.TimetableId))
                .Select(e => e.CourseId)
                .Distinct()
                .ToListAsync();

            if (!courseIds.Any()) return new List<Course>();

            return await _db.Courses
                .AsNoTracking()
                .Include(c => c.CoursePrograms).ThenInclude(cp => cp.Program)
                .Include(c => c.CourseGroups).ThenInclude(cg => cg.Group)
                .Where(c => courseIds.Contains(c.Id))
                .Distinct()
                .ToListAsync();
        }

        public async Task<InstructorAssignmentLoadSummary> GetInstructorLoadSummaryAsync(int instructorId, int? semesterId = null)
        {
            var semId = await GetEffectiveSemesterIdAsync(semesterId);
            var summary = new InstructorAssignmentLoadSummary();

            if (semId == 0) return summary;

            summary.AssignedCoursesCount = await _db.Courses
                .CountAsync(c => c.CourseInstructors.Any(ci => ci.InstructorId == instructorId) && (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == semId)));

            var ttIds = await _db.Timetables
                .AsNoTracking()
                .Where(t => t.SemesterId == semId)
                .Select(t => t.Id)
                .ToListAsync();

            if (ttIds.Any())
            {
                var entries = await _db.ScheduleEntries
                    .AsNoTracking()
                    .Where(e => e.InstructorId == instructorId && ttIds.Contains(e.TimetableId))
                    .ToListAsync();

                summary.ScheduledSessionsCount = entries.Count;
                summary.WeeklyHours = (int)Math.Round(entries.Sum(e => e.DurationMinutes) / 60.0);
            }

            summary.MaxHoursPerWeek = await _db.Instructors
                .Where(i => i.Id == instructorId)
                .Select(i => i.MaxHoursPerWeek)
                .FirstOrDefaultAsync();

            return summary;
        }
    }
}
