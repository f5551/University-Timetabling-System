using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Web.Services
{
    public class CourseUsageGuardService : ICourseUsageGuardService
    {
        private readonly AppDbContext _db;

        // The statuses that represent an active, resource-holding timetable
        private readonly TimetableStatus[] _activeStatuses = new[]
        {
            TimetableStatus.Generated,
            TimetableStatus.SubmittedForApproval,
            TimetableStatus.UnderReview,
            TimetableStatus.NeedsRevision,
            TimetableStatus.Approved,
            TimetableStatus.Published
        };

        public CourseUsageGuardService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<CourseUsageGuardResult> CanDeleteCourseAsync(int courseId)
        {
            return await GetCourseUsageSummaryAsync(courseId, checkAllTimetables: true);
        }

        public async Task<CourseUsageGuardResult> CanUnassignCourseAsync(int courseId)
        {
            return await GetCourseUsageSummaryAsync(courseId, checkAllTimetables: false);
        }

        public async Task<CourseUsageGuardResult> CanRemoveProgramPlanItemAsync(int planItemId)
        {
            var planItem = await _db.ProgramCoursePlanItems.FindAsync(planItemId);
            if (planItem == null) return new CourseUsageGuardResult { CanProceed = true };

            var result = new CourseUsageGuardResult();
            
            // 1. Check ScheduleEntries specifically linked to this plan item
            var entries = await _db.ScheduleEntries
                .Include(e => e.Timetable)
                .Where(e => e.ProgramCoursePlanItemId == planItemId && _activeStatuses.Contains(e.Timetable.Status))
                .ToListAsync();

            if (entries.Any())
            {
                result.CanProceed = false;
                result.BlockingScheduleEntries = entries.Count;
                result.BlockingTimetables.AddRange(entries.Select(e => $"{e.Timetable.Name} ({e.Timetable.Status})"));
            }

            // 2. Since UnscheduledSessions and TimetableLabSubgroups don't link to planItemId directly, 
            // we use the safe policy: block if the parent course is used in any active timetable in these tables.
            var unscheduled = await _db.UnscheduledSessions
                .Include(us => us.Timetable)
                .Where(us => us.CourseId == planItem.CourseId && _activeStatuses.Contains(us.Timetable.Status))
                .ToListAsync();
            
            if (unscheduled.Any())
            {
                result.CanProceed = false;
                result.BlockingUnscheduledSessions = unscheduled.Count;
                result.BlockingTimetables.AddRange(unscheduled.Select(us => $"{us.Timetable.Name} ({us.Timetable.Status})"));
            }

            var labSubgroups = await _db.TimetableLabSubgroups
                .Include(ls => ls.Timetable)
                .Where(ls => ls.CourseId == planItem.CourseId && _activeStatuses.Contains(ls.Timetable.Status))
                .ToListAsync();

            if (labSubgroups.Any())
            {
                result.CanProceed = false;
                result.BlockingLabSubgroups = labSubgroups.Count;
                result.BlockingTimetables.AddRange(labSubgroups.Select(ls => $"{ls.Timetable.Name} ({ls.Timetable.Status})"));
            }

            if (!result.CanProceed)
            {
                result.BlockingTimetables = result.BlockingTimetables.Distinct().ToList();
                result.BlockingReason = "Cannot remove this program assignment because the course is already used in active timetables.";
            }

            return result;
        }

        public async Task<System.Collections.Generic.List<int>> GetLockedProgramIdsForCourseAsync(int courseId)
        {
            var lockedProgramIds = new System.Collections.Generic.HashSet<int>();

            // 1. ScheduleEntries
            var entries = await _db.ScheduleEntries
                .Include(e => e.Timetable)
                .Where(e => e.CourseId == courseId && _activeStatuses.Contains(e.Timetable.Status))
                .Select(e => e.Timetable.ProgramId)
                .ToListAsync();
            
            foreach(var pId in entries.Where(id => id.HasValue)) lockedProgramIds.Add(pId.Value);

            // 2. UnscheduledSessions
            var unscheduled = await _db.UnscheduledSessions
                .Include(e => e.Timetable)
                .Where(e => e.CourseId == courseId && _activeStatuses.Contains(e.Timetable.Status))
                .Select(e => e.Timetable.ProgramId)
                .ToListAsync();
                
            foreach(var pId in unscheduled.Where(id => id.HasValue)) lockedProgramIds.Add(pId.Value);

            // 3. TimetableLabSubgroups
            var labSubgroups = await _db.TimetableLabSubgroups
                .Include(e => e.Timetable)
                .Where(e => e.CourseId == courseId && _activeStatuses.Contains(e.Timetable.Status))
                .Select(e => e.Timetable.ProgramId)
                .ToListAsync();
                
            foreach(var pId in labSubgroups.Where(id => id.HasValue)) lockedProgramIds.Add(pId.Value);

            return lockedProgramIds.ToList();
        }

        public async Task<CourseUsageGuardResult> GetCourseUsageSummaryAsync(int courseId, bool checkAllTimetables = false)
        {
            var result = new CourseUsageGuardResult();

            var entriesQuery = _db.ScheduleEntries.Include(e => e.Timetable).Where(e => e.CourseId == courseId);
            if (!checkAllTimetables) entriesQuery = entriesQuery.Where(e => _activeStatuses.Contains(e.Timetable.Status));
            var entries = await entriesQuery.ToListAsync();

            if (entries.Any())
            {
                result.CanProceed = false;
                result.BlockingScheduleEntries = entries.Count;
                result.BlockingTimetables.AddRange(entries.Select(e => $"{e.Timetable.Name} ({e.Timetable.Status})"));
            }

            var unscheduledQuery = _db.UnscheduledSessions.Include(us => us.Timetable).Where(us => us.CourseId == courseId);
            if (!checkAllTimetables) unscheduledQuery = unscheduledQuery.Where(us => _activeStatuses.Contains(us.Timetable.Status));
            var unscheduled = await unscheduledQuery.ToListAsync();

            if (unscheduled.Any())
            {
                result.CanProceed = false;
                result.BlockingUnscheduledSessions = unscheduled.Count;
                result.BlockingTimetables.AddRange(unscheduled.Select(us => $"{us.Timetable.Name} ({us.Timetable.Status})"));
            }

            var labSubgroupsQuery = _db.TimetableLabSubgroups.Include(ls => ls.Timetable).Where(ls => ls.CourseId == courseId);
            if (!checkAllTimetables) labSubgroupsQuery = labSubgroupsQuery.Where(ls => _activeStatuses.Contains(ls.Timetable.Status));
            var labSubgroups = await labSubgroupsQuery.ToListAsync();

            if (labSubgroups.Any())
            {
                result.CanProceed = false;
                result.BlockingLabSubgroups = labSubgroups.Count;
                result.BlockingTimetables.AddRange(labSubgroups.Select(ls => $"{ls.Timetable.Name} ({ls.Timetable.Status})"));
            }

            var conflictsQuery = _db.ScheduleConflicts.Include(sc => sc.Timetable).Where(sc => sc.AffectedCourseId == courseId);
            if (!checkAllTimetables) conflictsQuery = conflictsQuery.Where(sc => _activeStatuses.Contains(sc.Timetable!.Status));
            var conflicts = await conflictsQuery.ToListAsync();

            if (conflicts.Any())
            {
                result.CanProceed = false;
                result.BlockingConflicts = conflicts.Count;
                result.BlockingTimetables.AddRange(conflicts.Select(sc => $"{sc.Timetable!.Name} ({sc.Timetable.Status})"));
            }

            if (!result.CanProceed)
            {
                result.BlockingTimetables = result.BlockingTimetables.Distinct().ToList();
                result.BlockingReason = checkAllTimetables 
                    ? "Cannot delete this course because it is used in timetables (even Draft/Archived). Please delete/archive related timetables first." 
                    : "Cannot modify or delete this course because it is used in active timetables.";
            }

            return result;
        }
    }
}
