using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class DashboardReportService : IDashboardReportService
{
    private readonly AppDbContext _db;
    private readonly IRoomReportService _roomReport;
    public DashboardReportService(AppDbContext db, IRoomReportService roomReport) { _db = db; _roomReport = roomReport; }

    public async Task<OperationsDashboardViewModel> GetAsync()
    {
        var vm = new OperationsDashboardViewModel();
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        vm.CurrentSemesterName = current?.NameEn;
        vm.CurrentSemesterId = current?.Id;

        // Scope by current semester when available
        var coursesQ = _db.Courses.AsNoTracking().Include(c => c.CourseSemesters).Where(c => current == null || !c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == current.Id));
        var groupsQ  = _db.Groups.AsNoTracking().Where(g => current == null || g.SemesterId == current.Id);
        var ttIds    = await _db.Timetables.AsNoTracking().Where(t => current == null || t.SemesterId == current.Id).Select(t => t.Id).ToListAsync();
        var entries  = await _db.ScheduleEntries.AsNoTracking().Include(e => e.Course).Include(e => e.Group).Include(e => e.Instructor).Include(e => e.Room).Include(e => e.TimeSlot)
                        .Where(e => ttIds.Contains(e.TimetableId)).ToListAsync();
        var latestRunList = await _db.GenerationRuns.AsNoTracking()
            .Where(r => ttIds.Contains(r.TimetableId) && r.CompletedAt != null)
            .OrderByDescending(r => r.StartedAt)
            .ToListAsync();
        var latestRuns = latestRunList.GroupBy(r => r.TimetableId).Select(g => g.First()).ToList();
        var latestRunIds = latestRuns.Select(r => r.Id).ToList();

        var courses = await coursesQ.Include(c => c.AssignedInstructor).Include(c => c.CourseInstructors).Include(c => c.CourseGroups).ToListAsync();
        var groups = await groupsQ.ToListAsync();
        var instructors = await _db.Instructors.AsNoTracking().Include(i => i.Availability).ToListAsync();
        var rooms = await _db.Rooms.AsNoTracking().ToListAsync();
        var slots = await _db.TimeSlots.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.OrderIndex).ToListAsync();

        // Required vs scheduled
        vm.RequiredSessions = courses.Sum(c => Math.Max(1, c.SessionsPerWeek) * Math.Max(1, c.CourseGroups.Count == 0 ? 1 : c.CourseGroups.Count));
        vm.ScheduledSessions = entries.Count;
        vm.UnscheduledSessions = Math.Max(0, vm.RequiredSessions - vm.ScheduledSessions);
        if (latestRuns.Any())
        {
            vm.RequiredSessions = latestRuns.Sum(r => r.TotalRequiredSessions);
            vm.ScheduledSessions = latestRuns.Sum(r => r.TotalScheduledSessions);
            vm.UnscheduledSessions = latestRuns.Sum(r => r.TotalUnscheduledSessions);
        }
        vm.SchedulingCompletionPct = vm.RequiredSessions > 0
            ? Math.Min(100, (int)Math.Round(vm.ScheduledSessions * 100.0 / vm.RequiredSessions))
            : 0;
        vm.TotalConflicts = entries.Count(e => e.HasConflict);

        // Data readiness
        var dr = new List<DataIssueItem>();
        dr.Add(new() { Label = "Courses without instructor", Count = courses.Count(c => c.AssignedInstructorId == null && !c.CourseInstructors.Any()), Severity = "danger", ActionLabel = "Assign Instructor", ActionUrl = "/Courses" });
        dr.Add(new() { Label = "Courses without duration", Count = courses.Count(c => c.SessionDurationMinutes <= 0), Severity = "warning", ActionLabel = "Set Duration", ActionUrl = "/Courses" });
        dr.Add(new() { Label = "Courses without group assignment", Count = courses.Count(c => !c.CourseGroups.Any()), Severity = "warning", ActionLabel = "Link Groups", ActionUrl = "/Courses" });
        dr.Add(new() { Label = "Instructors without availability", Count = instructors.Count(i => !i.Availability.Any(a => a.IsAvailable)), Severity = "warning", ActionLabel = "Set Availability", ActionUrl = "/Instructors" });
        dr.Add(new() { Label = "Instructors without max load", Count = instructors.Count(i => i.MaxHoursPerWeek <= 0), Severity = "warning", ActionLabel = "Set Max Load", ActionUrl = "/Instructors" });
        dr.Add(new() { Label = "Rooms without capacity", Count = rooms.Count(r => r.Capacity <= 0), Severity = "danger", ActionLabel = "Fix Capacity", ActionUrl = "/Rooms" });
        dr.Add(new() { Label = "Rooms without type", Count = 0, Severity = "info", ActionLabel = "Fix Room Type", ActionUrl = "/Rooms" });
        dr.Add(new() { Label = "Groups without student count", Count = groups.Count(g => g.StudentsCount <= 0), Severity = "warning", ActionLabel = "Set Count", ActionUrl = "/Groups" });
        dr.Add(new() { Label = "Practical courses without lab rooms", Count = courses.Count(c => c.Type == CourseType.Practical && !rooms.Any(r => r.Type == RoomType.Lab || r.Type == RoomType.ComputerLab)), Severity = "danger", ActionLabel = "Add Lab Rooms", ActionUrl = "/Rooms" });
        dr.Add(new() { Label = "Time slots not configured", Count = slots.Count == 0 ? 1 : 0, Severity = "danger", ActionLabel = "Configure Slots", ActionUrl = "/TimeSlots" });
        vm.DataReadiness = dr;
        vm.DataIssues = dr.Sum(x => x.Count);

        // Unscheduled list (top 20)
        var scheduledByCourseGroup = entries.GroupBy(e => new { e.CourseId, e.GroupId }).ToDictionary(g => g.Key, g => g.Count());
        var unsched = new List<UnscheduledSessionItem>();
        if (latestRunIds.Any())
        {
            unsched = await _db.UnscheduledSessions.AsNoTracking()
                .Where(u => latestRunIds.Contains(u.GenerationRunId))
                .OrderBy(u => u.CourseCode).ThenBy(u => u.StudentGroupCode).ThenBy(u => u.SessionType).ThenBy(u => u.SessionIndex)
                .Select(u => new UnscheduledSessionItem
                {
                    CourseId = u.CourseId,
                    Course = u.CourseName ?? "",
                    Code = u.CourseCode ?? "",
                    Group = u.StudentGroupName ?? u.StudentGroupCode ?? "-",
                    Instructor = u.InstructorName ?? "-",
                    DurationMin = 0,
                    RoomType = u.RequiredRoomType ?? "Any",
                    Reason = u.FailureReasonTitle ?? "Unscheduled",
                    Suggested = u.FailureReasonDetails ?? "",
                    ActionLabel = "View Course",
                    ActionUrl = u.CourseId != null ? $"/Courses?highlightId={u.CourseId}" : "/Courses"
                })
                .Take(20)
                .ToListAsync();
        }
        else
        {
            foreach (var c in courses)
            {
                var courseGroups = c.CourseGroups.Any()
                    ? c.CourseGroups.Select(cg => cg.GroupId).ToList()
                    : new List<int>();
                if (!courseGroups.Any())
                {
                    unsched.Add(new UnscheduledSessionItem
                    {
                        CourseId = c.Id,
                        Course = c.NameEn, Code = c.Code, Group = "-",
                        Instructor = c.AssignedInstructor?.NameEn ?? "Not assigned",
                        DurationMin = c.SessionDurationMinutes, RoomType = c.RequiredRoomType?.ToString() ?? "Any",
                        Reason = "No groups assigned", Suggested = "Assign at least one student group",
                        ActionLabel = "Link Groups", ActionUrl = $"/Courses?highlightId={c.Id}"
                    });
                    continue;
                }
                foreach (var gid in courseGroups)
                {
                    var have = scheduledByCourseGroup.TryGetValue(new { CourseId = c.Id, GroupId = gid }, out var cnt) ? cnt : 0;
                    var need = Math.Max(1, c.SessionsPerWeek);
                    if (have < need)
                    {
                        var g = groups.FirstOrDefault(x => x.Id == gid);
                        var reasons = new List<string>();
                        if (c.AssignedInstructorId == null) reasons.Add("no instructor");
                        if (slots.Count == 0) reasons.Add("no time slots");
                        if (!instructors.Any(i => i.Availability.Any(a => a.IsAvailable))) reasons.Add("instructor availability missing");
                        unsched.Add(new UnscheduledSessionItem
                        {
                            CourseId = c.Id,
                            Course = c.NameEn, Code = c.Code, Group = g?.Name ?? $"#{gid}",
                            Instructor = c.AssignedInstructor?.NameEn ?? "-",
                            DurationMin = c.SessionDurationMinutes, RoomType = c.RequiredRoomType?.ToString() ?? "Any",
                            Reason = reasons.Any() ? string.Join(", ", reasons) : "Engine could not place",
                            Suggested = c.AssignedInstructorId == null ? "Assign instructor" : "Run scheduler",
                            ActionLabel = c.AssignedInstructorId == null ? "Assign Instructor" : "View Details",
                            ActionUrl = $"/Courses?highlightId={c.Id}"
                        });
                    }
                }
            }
        }
        vm.UnscheduledList = unsched.Take(20).ToList();

        // Conflicts list
        vm.Conflicts = entries.Where(e => e.HasConflict).Select(e => new ConflictItem
        {
            Type = e.ConflictNotes ?? "Conflict",
            Course = e.Course?.NameEn ?? "-",
            Group = e.Group?.Name ?? "-",
            Instructor = e.Instructor?.NameEn ?? "-",
            Room = e.Room?.Code ?? "-",
            Day = e.Day.ToString(),
            TimeSlot = e.TimeSlot?.Name ?? "-",
            Description = e.ConflictNotes ?? "Resource conflict",
            Fix = "Reassign room/time/instructor",
            ActionLabel = "View Timetable", ActionUrl = $"/Timetables/Details/{e.TimetableId}"
        }).Take(50).ToList();

        // Heatmap
        var days = new[] { DayOfWeekEnum.Sunday, DayOfWeekEnum.Monday, DayOfWeekEnum.Tuesday, DayOfWeekEnum.Wednesday, DayOfWeekEnum.Thursday };
        vm.Heatmap = days.Select(d => new HeatmapDay
        {
            Day = d.ToString(),
            Cells = slots.Select(s => new HeatmapCell
            {
                TimeSlot = s.Name,
                Count = entries.Count(e => e.Day == d && e.TimeSlotId == s.Id)
            }).ToList()
        }).ToList();

        // Instructor problems
        var instLoad = instructors.Select(i => new
        {
            i,
            Load = (int)Math.Round(entries.Where(e => e.InstructorId == i.Id).Sum(e => e.DurationMinutes > 0 ? e.DurationMinutes : 90) / 60.0),
            HasAvail = i.Availability.Any(a => a.IsAvailable),
            HasCourses = courses.Any(c => c.AssignedInstructorId == i.Id || c.CourseInstructors.Any(ci => ci.InstructorId == i.Id))
        }).ToList();
        vm.OverloadedInstructors = instLoad.Count(x => x.Load > x.i.MaxHoursPerWeek && x.i.MaxHoursPerWeek > 0);
        vm.InstructorProblems = instLoad.Where(x => (x.Load > x.i.MaxHoursPerWeek && x.i.MaxHoursPerWeek > 0) || !x.HasAvail || !x.HasCourses)
            .Select(x => new InstructorProblemItem
            {
                Id = x.i.Id, Name = x.i.NameEn, Load = x.Load, MaxLoad = x.i.MaxHoursPerWeek,
                Issue = (x.Load > x.i.MaxHoursPerWeek && x.i.MaxHoursPerWeek > 0) ? "Overloaded"
                      : !x.HasAvail ? "Missing availability" : "No courses",
                ActionLabel = !x.HasAvail ? "Set Availability" : "Manage",
                ActionUrl = $"/Instructors?highlightId={x.i.Id}"
            }).Take(15).ToList();

        // Room efficiency (using consistent Room Utilization logic)
        var roomReportSummary = await _roomReport.GetReportAsync(current?.Id, "ResourceHolding");
        var roomData = roomReportSummary.Rooms.Select(r =>
        {
            string issue = "";
            string actionLabel = "Manage Room";
            if (!r.IsActive) { issue = "Inactive"; actionLabel = "Activate"; }
            else if (r.Status == "Unused" || r.UtilizationPct == 0) { issue = "Unused"; actionLabel = "View Room"; }
            else if (r.Status == "High Load" || r.UtilizationPct > 90) { issue = "Overused"; actionLabel = "Review Schedule"; }
            else if (r.Status == "LowOccupancy" || r.UtilizationPct < 25) { issue = "Low occupancy"; actionLabel = "View Room"; }
            else if (r.Status == "Has Conflicts") { issue = "Has conflicts"; actionLabel = "View Conflicts"; }
            else if (r.Status == "MissingData") { issue = "Missing data"; actionLabel = "Fix Room"; }
            return new { r, issue, actionLabel };
        }).ToList();
        vm.ProblemRooms = roomData.Count(x => !string.IsNullOrEmpty(x.issue) && x.issue != "Unused");
        vm.RoomEfficiency = roomData.Where(x => !string.IsNullOrEmpty(x.issue))
            .Select(x => new RoomEfficiencyItem { 
                Id = x.r.Id, Code = x.r.Code, Name = x.r.Name, 
                UtilizationPct = x.r.UtilizationPct, Issue = x.issue, 
                ActionLabel = x.actionLabel, ActionUrl = $"/Rooms?highlightId={x.r.Id}" 
            })
            .OrderByDescending(x => x.UtilizationPct).Take(15).ToList();

        // Group load
        vm.GroupLoad = groups.Select(g =>
        {
            var ge = entries.Where(e => e.GroupId == g.Id).ToList();
            var weekly = ge.Count;
            var dayCounts = ge.GroupBy(e => e.Day).ToDictionary(x => x.Key, x => x.Count());
            var busiest = dayCounts.OrderByDescending(d => d.Value).FirstOrDefault();
            // Gaps: days with sessions where slot indices have holes
            var gaps = 0;
            foreach (var d in dayCounts.Keys)
            {
                var idxs = ge.Where(e => e.Day == d).Select(e => slots.FindIndex(s => s.Id == e.TimeSlotId)).Where(i => i >= 0).OrderBy(i => i).ToList();
                for (int i = 1; i < idxs.Count; i++) gaps += Math.Max(0, idxs[i] - idxs[i - 1] - 1);
            }
            // Required for this group from CourseGroups
            var req = courses.Where(c => c.CourseGroups.Any(cg => cg.GroupId == g.Id)).Sum(c => Math.Max(1, c.SessionsPerWeek));
            var pct = req > 0 ? Math.Min(100, (int)Math.Round(weekly * 100.0 / req)) : 0;
            string status = "Ready";
            string actionLabel = "View Group";
            if (!g.IsActive) { status = "Inactive"; actionLabel = "Activate"; }
            else if (req == 0) { status = "No Courses"; actionLabel = "Assign Courses"; }
            else if (weekly == 0) { status = "Unscheduled"; actionLabel = "View Schedule"; }
            else if (gaps > 3) { status = "Has Gaps"; actionLabel = "Review Load"; }
            else if (weekly > 25) { status = "Heavy Load"; actionLabel = "Review Load"; }
            else if (pct < 100) { status = "Incomplete Schedule"; actionLabel = "Manage Group"; }
            return new GroupLoadItem
            {
                Id = g.Id, Name = g.Name, WeeklyLoad = weekly, Gaps = gaps,
                BusiestDay = busiest.Key.ToString(), CompletionPct = pct, Status = status,
                ActionLabel = actionLabel, ActionUrl = $"/Groups?highlightId={g.Id}"
            };
        }).OrderByDescending(x => x.WeeklyLoad).Take(20).ToList();

        // System overview
        vm.TotalColleges = await _db.Colleges.CountAsync();
        vm.TotalDepartments = await _db.Departments.CountAsync();
        vm.TotalPrograms = await _db.Programs.CountAsync();
        vm.TotalCourses = await _db.Courses.CountAsync();
        vm.TotalInstructors = await _db.Instructors.CountAsync();
        vm.TotalRooms = await _db.Rooms.CountAsync();
        vm.TotalGroups = await _db.Groups.CountAsync();

        // Priority Actions Center
        var actions = new List<ActionCenterItem>();
        
        var criticalDataIssues = dr.Where(x => x.Severity == "danger" && x.Count > 0).ToList();
        if (criticalDataIssues.Any())
        {
            actions.Add(new ActionCenterItem { 
                Icon = "bi-database-exclamation text-danger", 
                Title = $"{criticalDataIssues.First().Count} {criticalDataIssues.First().Label}", 
                Description = "Critical data blockers preventing scheduling", 
                Severity = "danger", 
                ActionLabel = criticalDataIssues.First().ActionLabel, 
                ActionUrl = "#data-readiness" 
            });
        }
        else if (dr.Where(x => x.Severity == "warning" && x.Count > 0).Any())
        {
            var warningIssue = dr.First(x => x.Severity == "warning" && x.Count > 0);
            actions.Add(new ActionCenterItem { 
                Icon = "bi-exclamation-triangle text-warning", 
                Title = $"{warningIssue.Count} {warningIssue.Label}", 
                Description = "Incomplete data may affect scheduling results", 
                Severity = "warning", 
                ActionLabel = warningIssue.ActionLabel, 
                ActionUrl = "#data-readiness" 
            });
        }

        if (vm.UnscheduledSessions > 0)
        {
            actions.Add(new ActionCenterItem { 
                Icon = "bi-calendar-x text-danger", 
                Title = $"{vm.UnscheduledSessions} Unscheduled Sessions", 
                Description = "Sessions failed to be placed in the timetable", 
                Severity = "danger", 
                ActionLabel = "View Unscheduled", 
                ActionUrl = "#unscheduled-sessions" 
            });
        }

        if (vm.TotalConflicts > 0)
        {
            actions.Add(new ActionCenterItem { 
                Icon = "bi-shield-exclamation text-danger", 
                Title = $"{vm.TotalConflicts} Timetable Conflicts", 
                Description = "Resource or timing conflicts detected", 
                Severity = "danger", 
                ActionLabel = "Resolve Conflicts", 
                ActionUrl = "/Timetables/Conflicts" 
            });
        }

        if (vm.InstructorProblems.Any(x => x.Issue == "Overloaded" || x.Issue == "Missing availability"))
        {
            actions.Add(new ActionCenterItem { 
                Icon = "bi-person-x text-warning", 
                Title = $"{vm.InstructorProblems.Count(x => x.Issue == "Overloaded" || x.Issue == "Missing availability")} Instructor Issues", 
                Description = "Overloaded instructors or missing availability", 
                Severity = "warning", 
                ActionLabel = "Review Instructors", 
                ActionUrl = "#instructor-issues" 
            });
        }

        if (vm.RoomEfficiency.Any(x => x.Issue == "Overused" || x.Issue == "Capacity"))
        {
            actions.Add(new ActionCenterItem { 
                Icon = "bi-door-closed text-warning", 
                Title = $"{vm.ProblemRooms} Room Efficiency Issues", 
                Description = "Overused or poorly utilized rooms", 
                Severity = "warning", 
                ActionLabel = "Review Rooms", 
                ActionUrl = "#room-issues" 
            });
        }

        vm.PriorityActions = actions.Take(6).ToList();

        return vm;
    }
}
