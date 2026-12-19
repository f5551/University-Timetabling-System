using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Rendering;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;
using UniversityTimetablingSystem.Web.ViewModels.Reports;

namespace UniversityTimetablingSystem.Web.Services;

public class ReportsService : IReportsService
{
    private readonly AppDbContext _db;
    private readonly ISchedulingReadinessService _readinessSvc;
    private readonly IScheduleConflictService _conflictSvc;

    public ReportsService(AppDbContext db, ISchedulingReadinessService readinessSvc, IScheduleConflictService conflictSvc)
    {
        _db = db;
        _readinessSvc = readinessSvc;
        _conflictSvc = conflictSvc;
    }

    private async Task PopulateFilterLookups(ReportFilterBase filter)
    {
        var sems = await _db.Semesters.AsNoTracking().Where(x => x.IsActive).OrderByDescending(x => x.AcademicYear).ThenBy(x => x.NameAr).ToListAsync();
        filter.Semesters = sems.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = $"{x.NameAr} ({x.AcademicYear})" }).ToList();

        var progs = await _db.Programs.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.NameAr).ToListAsync();
        filter.Programs = progs.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.NameAr }).ToList();

        var depts = await _db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.NameAr).ToListAsync();
        filter.Departments = depts.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.NameAr }).ToList();

        var tts = await _db.Timetables.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync();
        filter.Timetables = tts.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.Name }).ToList();
    }

    public async Task<ProgramCourseAssignmentReportVm> GetProgramCourseAssignmentsAsync(ProgramCourseAssignmentReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.ProgramId.HasValue || !filter.SemesterId.HasValue) return filter;

        var allDbCourses = await _db.Courses.AsNoTracking()
            .Include(c => c.ProgramCoursePlanItems)
            .Include(c => c.CoursePrograms)
            .Include(c => c.CourseSemesters)
            .Include(c => c.AssignedInstructor)
            .Include(c => c.CourseGroups).ThenInclude(cg => cg.Group)
            .Where(c => c.IsActive)
            .ToListAsync();

        // 1. Determine Linked Courses based on new logic
        var linkedItems = new List<(Course Course, int StudyYear, string SemesterName, string PlanSource, ProgramCoursePlanItem? PlanItem)>();
        var addedCourseIds = new HashSet<int>();

        foreach(var c in allDbCourses)
        {
            var planItems = c.ProgramCoursePlanItems.Where(p => p.ProgramId == filter.ProgramId && p.IsActive).ToList();
            if (planItems.Any())
            {
                foreach(var p in planItems)
                {
                    bool matchYear = !filter.StudyYear.HasValue || filter.StudyYear.Value == 0 || p.StudyYear == filter.StudyYear;
                    bool matchSemester = !p.SemesterId.HasValue || p.SemesterId.Value == filter.SemesterId.Value;
                    
                    if (matchYear && matchSemester)
                    {
                        linkedItems.Add((c, p.StudyYear, p.SemesterId.HasValue ? filter.GetSemesterName(p.SemesterId.Value) : "All", "Plan Item Link", p));
                        addedCourseIds.Add(c.Id);
                    }
                }
            }
            else
            {
                // Fallback to legacy logic
                bool matchStudyYear = (!filter.StudyYear.HasValue || filter.StudyYear.Value == 0 || c.StudyYear == filter.StudyYear);
                bool matchDirectProgram = c.CoursePrograms.Any(cp => cp.ProgramId == filter.ProgramId);
                bool matchDirectSemester = c.CourseSemesters.Any(cs => cs.SemesterId == filter.SemesterId);
                
                bool isDirectLink = matchDirectProgram && matchDirectSemester && matchStudyYear;
                
                bool isGroupLink = c.CourseGroups.Any(cg => cg.Group != null 
                    && (cg.Group.ProgramId == filter.ProgramId || cg.Group.ProgramId == null)
                    && (cg.Group.SemesterId == filter.SemesterId || cg.Group.SemesterId == null)
                    && (!filter.StudyYear.HasValue || filter.StudyYear.Value == 0 || cg.Group.Year == filter.StudyYear));

                if (isDirectLink || isGroupLink)
                {
                    string src = "";
                    if (isDirectLink && isGroupLink) src = "Program + Group Link Legacy";
                    else if (isDirectLink) src = "Program Link Legacy";
                    else if (isGroupLink) src = "Group Link Legacy";

                    linkedItems.Add((c, c.StudyYear, filter.GetSemesterName(filter.SemesterId.Value), src, null));
                    addedCourseIds.Add(c.Id);
                }
            }
        }

        // 2. Cross-check with ScheduleEntries
        var timetableQuery = _db.Timetables.AsNoTracking()
            .Include(t => t.Entries).ThenInclude(e => e.Course)
            .Include(t => t.Entries).ThenInclude(e => e.Instructor)
            .Where(t => t.ProgramId == filter.ProgramId && t.SemesterId == filter.SemesterId);
            
        if (filter.StudyYear.HasValue && filter.StudyYear.Value > 0)
        {
            timetableQuery = timetableQuery.Where(t => t.StudyYear == filter.StudyYear || t.StudyYear == null);
        }

        var timetables = await timetableQuery.ToListAsync();
        var scheduledInstructors = new Dictionary<int, string>();

        foreach (var t in timetables)
        {
            foreach (var entry in t.Entries.Where(e => e.Course != null))
            {
                if (!addedCourseIds.Contains(entry.CourseId))
                {
                    var c = allDbCourses.FirstOrDefault(x => x.Id == entry.CourseId);
                    if (c != null)
                    {
                        linkedItems.Add((c, c.StudyYear, filter.GetSemesterName(filter.SemesterId.Value), "Scheduled Only", null));
                        addedCourseIds.Add(c.Id);
                    }
                }
                
                if (entry.Instructor != null && !scheduledInstructors.ContainsKey(entry.CourseId))
                {
                    scheduledInstructors[entry.CourseId] = entry.Instructor.NameAr;
                }
            }
        }

        // Filter and Build Dtos
        foreach (var item in linkedItems)
        {
            var c = item.Course;
            var p = item.PlanItem;
            
            int theory = p?.LectureHours ?? c.LectureHours;
            int prac = p?.TutorialHours ?? c.TutorialHours;
            int lab = p?.LabHours ?? c.LabHours;
            
            int reqSess = (theory + prac > 0 ? (int)Math.Ceiling((theory + prac) / 2.0) : 0) + (lab > 0 ? (int)Math.Ceiling(lab / 2.0) : 0);
            
            // Deduplicate group names
            var cgList = c.CourseGroups.Select(x => x.Group?.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
            var cg = string.Join(", ", cgList);
            
            bool hasAcademicInstructor = c.AssignedInstructorId != null;
            bool hasScheduledInstructor = scheduledInstructors.ContainsKey(c.Id);
            
            string instructorName = "Not assigned";
            if (hasAcademicInstructor) instructorName = c.AssignedInstructor!.NameAr;
            else if (hasScheduledInstructor) instructorName = scheduledInstructors[c.Id] + " (" + Helpers.L.T("Scheduled instructor only") + ")";

            string status = "Ready";
            if (item.PlanSource.Contains("Legacy") || item.PlanSource == "Scheduled Only")
            {
                bool hasDirectProgramLink = c.CoursePrograms.Any(cp => cp.ProgramId == filter.ProgramId);
                bool hasDirectSemesterLink = c.CourseSemesters.Any(cs => cs.SemesterId == filter.SemesterId);
                if (!hasDirectProgramLink) status = "Missing direct program link";
                else if (!hasDirectSemesterLink) status = "Missing Semester";
                else if (!c.CourseGroups.Any()) status = "Missing Groups";
                else if (!hasAcademicInstructor) status = "Missing Instructor";
            }
            else
            {
                if (!c.CourseGroups.Any()) status = "Missing Groups";
                else if (!hasAcademicInstructor) status = "Missing Instructor";
            }

            // Filtering based on Assignment Status
            bool include = true;
            if (!string.IsNullOrEmpty(filter.StatusFilter) && filter.StatusFilter != "All")
            {
                if (filter.StatusFilter == "Assigned" && !hasAcademicInstructor) include = false;
                if (filter.StatusFilter == "Unassigned" && hasAcademicInstructor) include = false;
                if (filter.StatusFilter == "MissingGroups" && !c.CourseGroups.Any()) include = false;
            }

            if (include)
            {
                string roomTypeDisplay = "Not specified";
                if (theory > 0 && prac == 0 && lab == 0) roomTypeDisplay = "Lecture Hall";
                else if (theory == 0 && prac > 0 && lab == 0) roomTypeDisplay = "Practical Room";
                else if (theory == 0 && prac == 0 && lab > 0) roomTypeDisplay = "Lab";
                else if (theory > 0 && (prac > 0 || lab > 0)) roomTypeDisplay = "Lecture Hall + Lab";

                filter.Items.Add(new ProgramCourseAssignmentItem
                {
                    CourseCode = c.Code,
                    CourseName = c.NameEn + " / " + c.NameAr,
                    StudyYear = item.StudyYear,
                    SemesterName = item.SemesterName,
                    PlanSource = item.PlanSource,
                    TheoryHours = theory,
                    PracticalHours = prac,
                    LabHours = lab,
                    RequiredSessions = reqSess,
                    AssignedInstructor = instructorName,
                    LinkedGroups = string.IsNullOrEmpty(cg) ? "No groups linked" : cg,
                    RequiredRoomType = roomTypeDisplay,
                    Status = status,
                    Source = item.PlanSource
                });
            }
        }

        filter.TotalCourses = filter.Items.Count;
        filter.AssignedCourses = filter.Items.Count(x => x.AssignedInstructor != "Not assigned" && !x.AssignedInstructor.Contains("Scheduled instructor only") && !x.AssignedInstructor.Contains("محاضر من الجدول فقط"));
        filter.UnassignedCourses = filter.TotalCourses - filter.AssignedCourses;
        filter.CoursesWithGroups = filter.Items.Count(x => x.LinkedGroups != "No groups linked");
        filter.CoursesWithoutGroups = filter.TotalCourses - filter.CoursesWithGroups;
        filter.TotalRequiredSessions = filter.Items.Sum(x => x.RequiredSessions);

        // Sorting
        filter.Items = filter.Items.OrderBy(x => x.StudyYear).ThenBy(x => x.CourseName).ToList();

        return filter;
    }

    public async Task<ProgramReadinessReportVm> GetProgramReadinessAsync(ProgramReadinessReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.ProgramId.HasValue || !filter.SemesterId.HasValue) return filter;

        var groups = await _db.Groups.Where(g => g.ProgramId == filter.ProgramId && g.IsActive).ToListAsync();
        var allowedDays = new List<string> { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday" };
        var allowedTimeSlotIds = await _db.TimeSlots.Where(t => t.IsActive).Select(t => t.Id).ToListAsync();
        var selectedGroupIds = groups.Select(g => g.Id).ToList();

        var req = new UniversityTimetablingSystem.Web.ViewModels.CheckReadinessRequest {
            SemesterId = filter.SemesterId.Value,
            ProgramId = filter.ProgramId.Value,
            StudyYear = null,
            SelectedGroupIds = selectedGroupIds,
            AllowedDays = allowedDays,
            AllowedTimeSlotIds = allowedTimeSlotIds,
            AllowUnassignedInstructor = false,
            IncludeUnlinkedCoursesForAllProgramGroups = false
        };
        var readiness = await _readinessSvc.CheckReadinessForCreateAsync(req);

        filter.ReadinessStatus = readiness.IsReady ? "Ready" : "Not Ready";
        filter.CriticalProblems = readiness.CriticalCount;
        filter.Warnings = readiness.WarningCount;
        filter.CriticalIssuesList = readiness.Items.Where(i => i.Level == "Critical").Select(i => i.Title + " - " + i.Description).ToList();
        filter.WarningsList = readiness.Items.Where(i => i.Level == "Warning").Select(i => i.Title + " - " + i.Description).ToList();

        return filter;
    }

    public async Task<CoursesByProgramReportVm> GetCoursesByProgramAsync(CoursesByProgramReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.ProgramId.HasValue) return filter;

        var allDbCourses = await _db.Courses.AsNoTracking()
            .Include(c => c.ProgramCoursePlanItems)
            .Include(c => c.CoursePrograms)
            .Include(c => c.CourseSemesters)
            .Include(c => c.AssignedInstructor)
            .Include(c => c.CourseGroups).ThenInclude(cg => cg.Group)
            .Where(c => c.IsActive)
            .ToListAsync();

        var linkedItems = new List<(Course Course, int StudyYear, string SemesterName, string PlanSource)>();
        
        foreach(var c in allDbCourses)
        {
            var planItems = c.ProgramCoursePlanItems.Where(p => p.ProgramId == filter.ProgramId && p.IsActive).ToList();
            if (planItems.Any())
            {
                foreach(var p in planItems)
                {
                    bool matchYear = !filter.StudyYear.HasValue || filter.StudyYear.Value == 0 || p.StudyYear == filter.StudyYear;
                    bool matchSemester = !filter.SemesterId.HasValue || p.SemesterId == filter.SemesterId;
                    if (matchYear && matchSemester)
                    {
                        linkedItems.Add((c, p.StudyYear, p.SemesterId.HasValue ? filter.GetSemesterName(p.SemesterId.Value) : "All", "Plan Item Link"));
                    }
                }
            }
            else
            {
                bool matchDirectProgram = c.CoursePrograms.Any(cp => cp.ProgramId == filter.ProgramId);
                if (matchDirectProgram)
                {
                    bool matchYear = !filter.StudyYear.HasValue || filter.StudyYear.Value == 0 || c.StudyYear == filter.StudyYear;
                    bool matchSemester = !filter.SemesterId.HasValue || c.CourseSemesters.Any(cs => cs.SemesterId == filter.SemesterId);
                    if (matchYear && matchSemester)
                    {
                        linkedItems.Add((c, c.StudyYear, filter.SemesterId.HasValue ? filter.GetSemesterName(filter.SemesterId.Value) : "All", "Program Link Legacy"));
                    }
                }
            }
        }

        filter.Items = linkedItems.Select(item => new CoursesByProgramItem
        {
            CourseCode = item.Course.Code,
            CourseName = item.Course.NameEn + " / " + item.Course.NameAr,
            StudyYear = item.StudyYear,
            SemesterName = item.SemesterName,
            PlanSource = item.PlanSource,
            TheoryHours = item.Course.LectureHours,
            PracticalHours = item.Course.LabHours,
            SessionType = item.Course.Type.ToString(),
            RequiredRoomType = item.Course.RequiredRoomType?.ToString() ?? "Any",
            LinkedGroups = string.Join(", ", item.Course.CourseGroups.Select(x => x.Group?.Name)),
            Instructor = item.Course.AssignedInstructor?.NameAr ?? "Unassigned"
        }).OrderBy(c => c.StudyYear).ThenBy(c => c.CourseName).ToList();

        return filter;
    }

    public async Task<InstructorAssignmentsReportVm> GetInstructorAssignmentsAsync(InstructorAssignmentsReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.SemesterId.HasValue) return filter;

        var q = _db.Instructors.AsNoTracking()
            .Include(i => i.CourseInstructors).ThenInclude(ci => ci.Course).ThenInclude(c => c.CoursePrograms).ThenInclude(cp => cp.Program)
            .Include(i => i.CourseInstructors).ThenInclude(ci => ci.Course).ThenInclude(c => c.CourseGroups).ThenInclude(cg => cg.Group)
            .Include(i => i.CourseInstructors).ThenInclude(ci => ci.Course).ThenInclude(c => c.CourseSemesters)
            .Where(i => i.IsActive);

        if (filter.DepartmentId.HasValue) q = q.Where(i => i.DepartmentId == filter.DepartmentId);
        if (filter.InstructorId.HasValue) q = q.Where(i => i.Id == filter.InstructorId);

        var instructors = await q.ToListAsync();

        foreach (var i in instructors)
        {
            var coursesInSem = i.CourseInstructors.Select(ci => ci.Course).Where(c => c != null && c.CourseSemesters.Any(cs => cs.SemesterId == filter.SemesterId)).ToList();
            if (filter.ProgramId.HasValue)
                coursesInSem = coursesInSem.Where(c => c.CoursePrograms.Any(cp => cp.ProgramId == filter.ProgramId)).ToList();

            if (!coursesInSem.Any() && filter.StatusFilter != "All") continue;

            filter.Items.Add(new InstructorAssignmentItem
            {
                InstructorName = i.NameAr,
                AcademicTitle = i.Title ?? "Instructor",
                AssignedCourses = string.Join(", ", coursesInSem.Select(c => c.Code)),
                Programs = string.Join(", ", coursesInSem.SelectMany(c => c.CoursePrograms.Select(cp => cp.Program?.NameAr)).Distinct()),
                StudentGroups = string.Join(", ", coursesInSem.SelectMany(c => c.CourseGroups.Select(cg => cg.Group?.Name)).Distinct()),
                WeeklyHours = coursesInSem.Sum(c => c.LectureHours + c.LabHours),
                NumberOfSessions = coursesInSem.Sum(c => c.SessionsPerWeek + c.LabSessionsPerWeek),
                AvailabilityStatus = i.Type == InstructorType.Fixed ? "Full Time" : "Part Time"
            });
        }

        return filter;
    }

    public async Task<InstructorWorkloadReportVm> GetInstructorWorkloadAsync(InstructorWorkloadReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.SemesterId.HasValue) return filter;

        var q = _db.Instructors.AsNoTracking()
            .Include(i => i.CourseInstructors).ThenInclude(ci => ci.Course).ThenInclude(c => c.CourseSemesters)
            .Where(i => i.IsActive);

        if (filter.DepartmentId.HasValue) q = q.Where(i => i.DepartmentId == filter.DepartmentId);

        var instructors = await q.ToListAsync();

        var entries = new List<ScheduleEntry>();
        if (filter.TimetableId.HasValue)
        {
            entries = await _db.ScheduleEntries.AsNoTracking()
                .Include(e => e.Course)
                .Where(e => e.TimetableId == filter.TimetableId)
                .ToListAsync();
        }

        foreach (var i in instructors)
        {
            int assignedHours = 0;
            int scheduledSessions = 0;

            if (filter.TimetableId.HasValue)
            {
                var iEntries = entries.Where(e => e.InstructorId == i.Id).ToList();
                scheduledSessions = iEntries.Count;
                assignedHours = iEntries.Sum(e => e.Course?.SessionDurationMinutes ?? 90) / 60;
            }
            else
            {
                var coursesInSem = i.CourseInstructors.Select(ci => ci.Course).Where(c => c != null && c.CourseSemesters.Any(cs => cs.SemesterId == filter.SemesterId)).ToList();
                assignedHours = coursesInSem.Sum(c => c.LectureHours + c.LabHours);
                scheduledSessions = coursesInSem.Sum(c => c.SessionsPerWeek + c.LabSessionsPerWeek);
            }

            double pct = i.MaxHoursPerWeek > 0 ? ((double)assignedHours / i.MaxHoursPerWeek) * 100 : 0;
            
            string status = "Normal";
            if (assignedHours == 0) status = "No Load";
            else if (assignedHours > i.MaxHoursPerWeek) status = "Overloaded";
            else if (pct >= 90) status = "Near Limit";

            if (!string.IsNullOrEmpty(filter.StatusFilter) && filter.StatusFilter != "All" && filter.StatusFilter != status)
                continue;

            filter.Items.Add(new InstructorWorkloadItem
            {
                InstructorName = i.NameAr,
                MaxWeeklyHours = i.MaxHoursPerWeek,
                AssignedWeeklyHours = assignedHours,
                ScheduledSessions = scheduledSessions,
                LoadPercentage = Math.Round(pct, 2),
                Status = status
            });
        }

        return filter;
    }

    public async Task<RoomUtilizationReportVm> GetRoomUtilizationAsync(RoomUtilizationReportVm filter)
    {
        await PopulateFilterLookups(filter);
        
        filter.IsCumulative = !filter.TimetableId.HasValue;

        var q = _db.Rooms.AsNoTracking(); // Don't filter by IsActive here to see usage of inactive rooms
        if (filter.RoomType.HasValue) q = q.Where(r => r.Type == filter.RoomType);

        var rooms = await q.ToListAsync();
        
        var entriesQuery = _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .Include(e => e.Timetable)
            .AsQueryable();
            
        if (filter.TimetableId.HasValue)
        {
            entriesQuery = entriesQuery.Where(e => e.TimetableId == filter.TimetableId);
        }
        else
        {
            var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
            entriesQuery = entriesQuery.Where(e => e.Timetable != null && resourceHoldingStatuses.Contains(e.Timetable.Status));
        }
        
        var entries = await entriesQuery.ToListAsync();

        var timetableIds = entries.Select(e => e.TimetableId).Distinct().ToList();
        var snapshots = await _db.TimetableGroupSnapshots.Where(s => timetableIds.Contains(s.TimetableId)).ToDictionaryAsync(s => $"{s.TimetableId}_{s.StudentGroupId}", s => s.StudentCountAtGeneration);

        // Calculate maxSlots
        int maxSlots = 30; // default
        if (filter.TimetableId.HasValue)
        {
            var tt = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == filter.TimetableId);
            if (tt != null)
            {
                int daysCount = string.IsNullOrWhiteSpace(tt.AllowedDays) ? 6 : tt.AllowedDays.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
                int slotsCount = string.IsNullOrWhiteSpace(tt.AllowedTimeSlotIds) ? 5 : tt.AllowedTimeSlotIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
                if (daysCount > 0 && slotsCount > 0)
                {
                    maxSlots = daysCount * slotsCount;
                }
            }
        }
        else
        {
            // If cumulative, maxSlots could be based on the total number of unique Timetables in entries?
            // For now, let's keep it based on default 30, but the percentage can exceed 100%.
            int uniqueTimetables = entries.Select(e => e.TimetableId).Distinct().Count();
            if (uniqueTimetables > 0) maxSlots = 30 * uniqueTimetables;
        }

        foreach (var r in rooms)
        {
            var rEntries = entries.Where(e => e.RoomId == r.Id).ToList();
            if (!r.IsActive && !rEntries.Any()) continue; // Skip unused inactive rooms

            int usedSlots = rEntries.Select(e => new { e.Day, e.TimeSlotId }).Distinct().Count();
            
            double pct = 0;
            if (maxSlots > 0)
            {
                pct = (usedSlots / (double)maxSlots) * 100;
                if (filter.TimetableId.HasValue) pct = Math.Min(100, pct); // Only cap if looking at a single timetable
            }

            string status = "Normal";
            if (usedSlots == 0) status = "Unused";
            else if (usedSlots > maxSlots * 0.8) status = "High Usage";
            else if (usedSlots < maxSlots * 0.3) status = "Low Usage";

            int maxOcc = 0;
            int avgOcc = 0;
            if (rEntries.Any())
            {
                var occupancies = rEntries.Select(e => e.TimetableLabSubgroupId != null ? (e.TimetableLabSubgroup?.StudentCount ?? 0) : (snapshots.TryGetValue($"{e.TimetableId}_{e.GroupId}", out var count) ? count : (e.Group?.StudentsCount ?? 0))).ToList();
                maxOcc = occupancies.Max();
                avgOcc = (int)occupancies.Average();
            }

            if (!string.IsNullOrEmpty(filter.StatusFilter) && filter.StatusFilter != "All" && filter.StatusFilter != status)
                continue;

            filter.Items.Add(new RoomUtilizationItem
            {
                RoomCode = r.Code,
                RoomName = r.Name,
                RoomType = r.Type.ToString(),
                Capacity = r.Capacity,
                IsActive = r.IsActive,
                ScheduledSessions = rEntries.Count,
                UsedTimeSlots = usedSlots,
                MaxAvailableSlots = maxSlots,
                UtilizationPercentage = Math.Round(pct, 2),
                MaxOccupancy = maxOcc,
                AverageOccupancy = avgOcc,
                Status = status
            });
        }

        // Sort: High Usage first, then Normal, then Low Usage, then Unused, then inactive
        filter.Items = filter.Items
            .OrderByDescending(x => x.IsActive)
            .ThenByDescending(x => x.UtilizationPercentage)
            .ToList();

        return filter;
    }

    public async Task<StudentGroupLoadReportVm> GetStudentGroupLoadAsync(StudentGroupLoadReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.TimetableId.HasValue) return filter;

        var tt = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == filter.TimetableId);
        if (tt == null) return filter;

        var q = _db.Groups.AsNoTracking().Include(g => g.Program).Where(g => g.IsActive);
        if (filter.ProgramId.HasValue) q = q.Where(g => g.ProgramId == filter.ProgramId);
        if (filter.StudyYear.HasValue && filter.StudyYear.Value > 0) q = q.Where(g => g.Year == filter.StudyYear);

        var groups = await q.ToListAsync();
        var entries = await _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.TimetableLabSubgroup)
            .Where(e => e.TimetableId == filter.TimetableId).ToListAsync();

        foreach (var g in groups)
        {
            var gEntries = entries.Where(e => e.GroupId == g.Id).ToList();
            if (!gEntries.Any()) continue;

            var theoryEntries = gEntries.Where(e => e.TimetableLabSubgroupId == null).ToList();
            var labGroups = gEntries.Where(e => e.TimetableLabSubgroupId != null).GroupBy(e => e.TimetableLabSubgroup);

            if (!labGroups.Any())
            {
                int schedSess = gEntries.Count;
                int hours = gEntries.Sum(e => e.Course?.SessionDurationMinutes ?? 90) / 60;
                
                filter.Items.Add(new StudentGroupLoadItem
                {
                    StudentGroup = g.Name,
                    Program = g.Program?.NameAr ?? "-",
                    StudyYear = g.Year,
                    RequiredSessions = schedSess,
                    ScheduledSessions = schedSess,
                    WeeklyHours = hours,
                    Status = schedSess > 20 ? "Heavy Load" : "Normal"
                });
            }
            else
            {
                int tSched = theoryEntries.Count;
                int tHours = theoryEntries.Sum(e => e.Course?.SessionDurationMinutes ?? 90) / 60;
                
                filter.Items.Add(new StudentGroupLoadItem
                {
                    StudentGroup = g.Name + " (Theory)",
                    Program = g.Program?.NameAr ?? "-",
                    StudyYear = g.Year,
                    RequiredSessions = tSched,
                    ScheduledSessions = tSched,
                    WeeklyHours = tHours,
                    Status = tSched > 20 ? "Heavy Load" : "Normal"
                });

                foreach (var labGroup in labGroups)
                {
                    int lSched = labGroup.Count();
                    int lHours = labGroup.Sum(e => e.Course?.SessionDurationMinutes ?? 90) / 60;
                    filter.Items.Add(new StudentGroupLoadItem
                    {
                        StudentGroup = labGroup.Key?.Name ?? "Lab",
                        Program = g.Program?.NameAr ?? "-",
                        StudyYear = g.Year,
                        RequiredSessions = lSched,
                        ScheduledSessions = lSched,
                        WeeklyHours = lHours,
                        Status = "Normal"
                    });
                }
            }
        }

        return filter;
    }

    public async Task<UnscheduledSessionsReportVm> GetUnscheduledSessionsAsync(UnscheduledSessionsReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.TimetableId.HasValue) return filter;

        var tt = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == filter.TimetableId);

        var unsched = await _db.UnscheduledSessions.AsNoTracking()
            .Where(u => u.TimetableId == filter.TimetableId)
            .ToListAsync();

        var courseCodes = unsched.Select(u => u.CourseCode).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
        var courses = await _db.Courses.AsNoTracking()
            .Include(c => c.ProgramCoursePlanItems)
            .Where(c => courseCodes.Contains(c.Code))
            .ToListAsync();

        filter.Items = unsched.Select(u => {
            var c = courses.FirstOrDefault(x => x.Code == u.CourseCode);
            int? studyYear = null;
            string semesterName = "Unknown";
            if (c != null && tt != null)
            {
                var plan = c.ProgramCoursePlanItems.FirstOrDefault(p => p.ProgramId == tt.ProgramId && p.IsActive && (p.SemesterId == null || p.SemesterId == tt.SemesterId));
                if (plan != null)
                {
                    studyYear = plan.StudyYear;
                    semesterName = plan.SemesterId.HasValue ? filter.GetSemesterName(plan.SemesterId.Value) : "All";
                }
                else
                {
                    studyYear = c.StudyYear;
                    semesterName = "Legacy";
                }
            }

            return new UnscheduledSessionItem
            {
                Course = u.CourseName ?? "-",
                CourseCode = u.CourseCode ?? "-",
                StudyYear = studyYear,
                SemesterName = semesterName,
                SessionType = u.SessionType ?? "-",
                StudentGroup = u.StudentGroupName ?? "-",
                TimetableLabSubgroupName = u.TimetableLabSubgroupName,
                Instructor = u.InstructorName ?? "-",
                Reason = u.FailureReasonTitle ?? "Unknown",
                SuggestedAction = "Review requirements"
            };
        }).ToList();

        return filter;
    }

    public async Task<ConflictsReportVm> GetConflictsAsync(ConflictsReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.TimetableId.HasValue) return filter;

        // Utilizing Conflicts Module V1 as requested
        var conflicts = await _conflictSvc.GetConflictsByTimetableAsync(filter.TimetableId.Value);

        filter.Items = conflicts.Select(c => 
        {
            string affectedRes = c.AffectedInstructor?.NameAr ?? c.AffectedRoom?.Name ?? c.AffectedGroup?.Name ?? "-";
            if (c.ConflictType == "GroupDoubleBooking" && c.FirstScheduleEntry != null && c.SecondScheduleEntry != null)
            {
                string g1 = c.FirstScheduleEntry.TimetableLabSubgroup?.Name ?? c.FirstScheduleEntry.Group?.Name ?? "-";
                string g2 = c.SecondScheduleEntry.TimetableLabSubgroup?.Name ?? c.SecondScheduleEntry.Group?.Name ?? "-";
                if (g1 != g2) {
                    affectedRes = $"{g1} vs {g2}";
                } else {
                    affectedRes = g1;
                }
            }
            else if (c.AffectedGroup != null && c.FirstScheduleEntry?.TimetableLabSubgroup != null)
            {
                affectedRes = c.FirstScheduleEntry.TimetableLabSubgroup.Name;
            }

            return new ConflictItem
            {
                ConflictType = c.ConflictType,
                Severity = c.Severity,
                Day = c.DayOfWeek ?? "-",
                Time = c.AffectedTimeSlot?.Name ?? "-",
                AffectedResource = affectedRes,
                AffectedSessions = "Review in Conflict UI",
                BlocksPublishing = c.Severity == "Critical"
            };
        }).ToList();

        return filter;
    }

    public async Task<TimetableQualityReportVm> GetTimetableQualityAsync(TimetableQualityReportVm filter)
    {
        await PopulateFilterLookups(filter);
        if (!filter.TimetableId.HasValue) return filter;

        var tt = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == filter.TimetableId);
        if (tt == null) return filter;

        var entriesCount = await _db.ScheduleEntries.CountAsync(e => e.TimetableId == filter.TimetableId);
        var unschedCount = await _db.UnscheduledSessions.CountAsync(u => u.TimetableId == filter.TimetableId);
        var conflicts = await _db.ScheduleConflicts.AsNoTracking().Where(c => c.TimetableId == filter.TimetableId).ToListAsync();

        int total = entriesCount + unschedCount;
        double comp = total > 0 ? ((double)entriesCount / total) * 100 : 0;

        filter.CompletionPercentage = Math.Round(comp, 2);
        filter.ScheduledSessions = entriesCount;
        filter.UnscheduledSessions = unschedCount;
        filter.TotalRequiredSessions = total;
        filter.CriticalConflicts = conflicts.Count(c => c.Severity == "Critical");
        filter.WarningConflicts = conflicts.Count(c => c.Severity == "Warning");
        
        var entries = await _db.ScheduleEntries.AsNoTracking().Where(e => e.TimetableId == filter.TimetableId).ToListAsync();
        filter.RoomsUsed = entries.Select(e => e.RoomId).Distinct().Count();
        filter.InstructorsUsed = entries.Where(e => e.InstructorId.HasValue).Select(e => e.InstructorId).Distinct().Count();
        filter.GroupsCovered = entries.Select(e => e.GroupId).Distinct().Count();
        
        filter.PublishStatus = tt.Status.ToString();
        
        if (filter.CriticalConflicts > 0 || comp < 90) filter.OverallRating = "Needs Review";
        else if (comp == 100 && filter.WarningConflicts == 0) filter.OverallRating = "Excellent";
        else filter.OverallRating = "Good";

        return filter;
    }
    public async Task PopulatePracticalCapacityAuditLookupsAsync(PracticalCapacityAuditReportVm filter)
    {
        var sems = await _db.Semesters.AsNoTracking()
            .OrderByDescending(x => x.IsActive)
            .ThenByDescending(x => x.AcademicYear)
            .ThenBy(x => x.NameAr)
            .ToListAsync();
        filter.Semesters = sems.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = $"{x.NameAr} ({x.AcademicYear})" }).ToList();

        var progs = await _db.Programs.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.NameAr).ToListAsync();
        filter.Programs = progs.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.NameAr }).ToList();

        filter.StudyYears = new List<SelectListItem>
        {
            new SelectListItem { Value = "1", Text = "Year 1" },
            new SelectListItem { Value = "2", Text = "Year 2" },
            new SelectListItem { Value = "3", Text = "Year 3" },
            new SelectListItem { Value = "4", Text = "Year 4" },
            new SelectListItem { Value = "5", Text = "Year 5" }
        };

        filter.Scopes = new List<SelectListItem>
        {
            new SelectListItem { Value = "All", Text = "All Timetables" },
            new SelectListItem { Value = "ActiveResourceHolding", Text = "Active/Resource Holding (Generated, Published, Approved)" },
            new SelectListItem { Value = TimetableStatus.Generated.ToString(), Text = "Generated" },
            new SelectListItem { Value = TimetableStatus.Published.ToString(), Text = "Published" }
        };

        var ttQuery = _db.Timetables.AsNoTracking().AsQueryable();
        if (filter.SemesterId.HasValue) ttQuery = ttQuery.Where(t => t.SemesterId == filter.SemesterId.Value);
        if (filter.ProgramId.HasValue) ttQuery = ttQuery.Where(t => t.ProgramId == filter.ProgramId.Value);
        if (filter.StudyYear.HasValue && filter.StudyYear.Value > 0) ttQuery = ttQuery.Where(t => t.StudyYear == filter.StudyYear.Value);
        
        if (!string.IsNullOrWhiteSpace(filter.Scope) && filter.Scope != "All")
        {
            if (filter.Scope == "ActiveResourceHolding")
            {
                var activeStatuses = new[] { TimetableStatus.Generated, TimetableStatus.Published, TimetableStatus.Approved };
                ttQuery = ttQuery.Where(t => activeStatuses.Contains(t.Status));
            }
            else if (Enum.TryParse<TimetableStatus>(filter.Scope, out var st))
            {
                ttQuery = ttQuery.Where(t => t.Status == st);
            }
        }

        var tts = await ttQuery.OrderByDescending(x => x.CreatedAt).ToListAsync();
        filter.Timetables = tts.Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.Name }).ToList();
    }

    public async Task<PracticalCapacityAuditReportVm> GetPracticalCapacityAuditAsync(PracticalCapacityAuditReportVm filter)
    {
        var result = new PracticalCapacityAuditVm();

        var query = _db.Timetables.AsNoTracking()
            .Include(t => t.Entries).ThenInclude(e => e.Course)
            .Include(t => t.Entries).ThenInclude(e => e.Room)
            .Include(t => t.Entries).ThenInclude(e => e.Instructor)
            .Include(t => t.Entries).ThenInclude(e => e.Group)
            .Include(t => t.Entries).ThenInclude(e => e.TimetableLabSubgroup)
            .Include(t => t.Entries).ThenInclude(e => e.TimeSlot)
            .Include(t => t.UnscheduledSessions)
            .Include(t => t.Program)
            .AsQueryable();

        if (filter.SemesterId.HasValue) query = query.Where(t => t.SemesterId == filter.SemesterId.Value);
        if (filter.ProgramId.HasValue) query = query.Where(t => t.ProgramId == filter.ProgramId.Value);
        if (filter.StudyYear.HasValue && filter.StudyYear.Value > 0) query = query.Where(t => t.StudyYear == filter.StudyYear.Value);
        if (filter.TimetableId.HasValue) query = query.Where(t => t.Id == filter.TimetableId.Value);

        if (!string.IsNullOrEmpty(filter.Scope) && filter.Scope != "All")
        {
            if (Enum.TryParse<TimetableStatus>(filter.Scope, out var status))
                query = query.Where(t => t.Status == status);
            else if (filter.Scope == "ActiveResourceHolding")
                query = query.Where(t => t.Status == TimetableStatus.Published || t.Status == TimetableStatus.Generated || t.Status == TimetableStatus.Approved);
        }

        var timetables = await query.ToListAsync();
        var planItems = await _db.ProgramCoursePlanItems.Include(p => p.Course).AsNoTracking().Where(p => p.IsActive).ToListAsync();

        // 1. Calculate SlotsPerRoom based on union of timetable configs
        var allDays = new HashSet<DayOfWeekEnum>();
        var allSlots = new HashSet<string>();
        int activeSlotsCount = await _db.TimeSlots.CountAsync(ts => ts.IsActive);
        
        foreach (var tt in timetables)
        {
            foreach (var d in tt.GetAllowedDaysList()) allDays.Add(d);

            if (!string.IsNullOrWhiteSpace(tt.AllowedTimeSlotIds))
            {
                foreach (var s in tt.AllowedTimeSlotIds.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    allSlots.Add(s.Trim());
            }
        }

        if (allDays.Count > 0 && allSlots.Count > 0)
        {
            result.SlotsPerRoom = allDays.Count * allSlots.Count;
        }
        else if (allDays.Count > 0 && allSlots.Count == 0)
        {
            result.SlotsPerRoom = allDays.Count * activeSlotsCount;
        }
        else
        {
            result.SlotsPerRoom = 24; // Fallback
            result.IsFallbackCapacity = true;
        }

        // 2. Count EngineSessions per Group/Course for mismatch calculation
        var engineCounts = new Dictionary<string, int>(); // Key: "TimetableId_CourseId_GroupId"
        
        var allEntries = timetables.SelectMany(t => t.Entries).Where(e => e.IsPractical).ToList();
        var allUnscheduled = timetables.SelectMany(t => t.UnscheduledSessions).Where(u => u.SessionType == "Practical").ToList();
        var studioRooms = await _db.Rooms.Where(r => r.IsActive && r.Type == RoomType.Studio).Select(r => r.Code).ToListAsync();
        string sampleStudio = studioRooms.FirstOrDefault() ?? "Any Studio";
        
        foreach (var e in allEntries)
        {
            if (e.CourseId > 0 && e.GroupId > 0)
            {
                string key = $"{e.TimetableId}_{e.CourseId}_{e.GroupId}";
                if (!engineCounts.ContainsKey(key)) engineCounts[key] = 0;
                engineCounts[key]++;
            }

            var info = new MissingPracticalSessionInfo
            {
                TimetableId = e.TimetableId,
                CourseId = e.CourseId,
                ScheduleEntryId = e.Id,
                TimetableName = e.Timetable?.Name ?? "",
                ProgramName = e.Timetable?.Program?.NameAr ?? "",
                StudyYear = e.Timetable?.StudyYear,
                CourseCode = e.Course?.Code ?? "",
                CourseName = e.Course?.NameAr ?? "",
                MainGroup = e.Group?.Code ?? "",
                LabSubgroup = e.TimetableLabSubgroup?.Name ?? "",
                RoomName = e.Room?.Code ?? "",
                RoomType = e.Room?.Type.ToString() ?? "",
                Day = e.Day.ToString(),
                TimeSlot = e.TimeSlot?.Name ?? "",
                Instructor = e.Instructor?.NameAr ?? ""
            };

            if (e.Room?.Type == RoomType.Lab)
            {
                result.ScheduledInLabs++;
                info.Status = "Scheduled in Lab";

                // Check for Rebalancing Opportunity
                if (e.Course?.PracticalRoomType == RoomType.Studio || e.Course?.PracticalRoomType == RoomType.ComputerLab)
                {
                    result.RebalancingOpportunities.Add(new RebalancingOpportunity
                    {
                        ScheduleEntryId = e.Id,
                        TimetableId = e.TimetableId,
                        TimetableName = info.TimetableName,
                        CourseCode = info.CourseCode,
                        CourseName = info.CourseName,
                        Group = info.MainGroup + (string.IsNullOrEmpty(info.LabSubgroup) ? "" : $" ({info.LabSubgroup})"),
                        CurrentRoom = e.Room.Code,
                        RequiredRoomType = e.Course.PracticalRoomType.ToString() ?? "",
                        IsStudioCompatible = true,
                        SuggestedStudioRoom = sampleStudio,
                        DayTime = $"{info.Day} / {info.TimeSlot}"
                    });
                }
            }
            else if (e.Room?.Type == RoomType.Studio || e.Room?.Type == RoomType.ComputerLab)
            {
                result.ScheduledInStudioOrComputerLab++;
                info.Status = $"Scheduled in {e.Room.Type}";
            }
            else
            {
                result.ScheduledInInvalidRooms++;
                info.Status = "Invalid Room Type";
            }
            
            result.TotalScheduled++;
            result.DetailedEntries.Add(info);
        }
        
        foreach (var u in allUnscheduled)
        {
            if (u.CourseId.HasValue && u.StudentGroupId.HasValue)
            {
                string key = $"{u.TimetableId}_{u.CourseId.Value}_{u.StudentGroupId.Value}";
                if (!engineCounts.ContainsKey(key)) engineCounts[key] = 0;
                engineCounts[key]++;
            }

            result.UnscheduledPracticalSessions++;
            
            string reason = string.Empty;
            if (!string.IsNullOrWhiteSpace(u.FailureReasonCode) && u.FailureReasonCode != "Unknown") 
                reason = u.FailureReasonCode;
            
            if (string.IsNullOrWhiteSpace(reason) && !string.IsNullOrWhiteSpace(u.FailureReasonTitle)) 
                reason = u.FailureReasonTitle;

            if (string.IsNullOrWhiteSpace(reason) && !string.IsNullOrWhiteSpace(u.FailureReasonDetails))
            {
                try 
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(u.FailureReasonDetails);
                    if (doc.RootElement.TryGetProperty("mainReason", out var prop))
                        reason = prop.GetString() ?? "";
                    else
                        reason = u.FailureReasonDetails;
                }
                catch { reason = u.FailureReasonDetails; }
            }
            
            if (string.IsNullOrWhiteSpace(reason)) reason = "Other / Unknown";

            if (reason == "MissingPracticalInstructorAssignment") result.UnscheduledMissingInstructor++;
            else if (reason == "AllPracticalInstructorsBusy" || reason.Contains("Instructor")) result.UnscheduledInstructorBusy++;
            else if (reason == "GroupOrSubgroupBusy" || reason == "MainGroupBusy" || reason.Contains("Group")) result.UnscheduledGroupBusy++;
            else if (reason == "NoFreeLab" || reason == "RoomConflict" || reason.Contains("Room") || reason.Contains("Lab")) result.UnscheduledNoLabAvailable++;
            else if (reason == "NoCommonIntersection" || reason.Contains("Intersection")) result.UnscheduledNoIntersection++;
            else result.UnscheduledOther++;

            result.DetailedEntries.Add(new MissingPracticalSessionInfo
            {
                TimetableId = u.TimetableId,
                CourseId = u.CourseId,
                UnscheduledSessionId = u.Id,
                TimetableName = u.Timetable?.Name ?? "",
                ProgramName = u.Timetable?.Program?.NameAr ?? "",
                StudyYear = u.Timetable?.StudyYear,
                CourseCode = u.CourseCode ?? "",
                CourseName = u.CourseName ?? "",
                MainGroup = u.StudentGroupCode ?? "",
                LabSubgroup = u.TimetableLabSubgroupName ?? "",
                Status = "Unscheduled",
                FailureReason = reason,
                Instructor = u.InstructorName ?? ""
            });
        }

        result.EnginePracticalDemand = result.ScheduledInLabs + result.ScheduledInStudioOrComputerLab + result.ScheduledInInvalidRooms + result.UnscheduledPracticalSessions;

        // 3. Compare Planned vs Engine Demand
        foreach (var tt in timetables)
        {
            var groupIds = string.IsNullOrWhiteSpace(tt.SelectedGroupIds) ? new List<int>() : tt.SelectedGroupIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
            var ttGroups = _db.Groups.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToList();
            var ttLabSubgroups = _db.TimetableLabSubgroups.AsNoTracking().Where(ls => ls.TimetableId == tt.Id).ToList();
            var programId = tt.ProgramId;
            var studyYear = tt.StudyYear;
            var semesterId = tt.SemesterId;

            var ttPlanItems = planItems.Where(p => p.ProgramId == programId 
                && (studyYear == null || p.StudyYear == studyYear)
                && (semesterId == null || p.SemesterId == semesterId)
                && p.EffectiveLabHours > 0).ToList();

            foreach (var group in ttGroups)
            {
                foreach (var planItem in ttPlanItems)
                {
                    var labSessions = (int)Math.Ceiling(planItem.EffectiveLabHours / 2.0);
                    if (labSessions == 0) continue;

                    var groupCourseSubgroups = ttLabSubgroups.Where(ls => ls.OriginalStudentGroupId == group.Id && ls.CourseId == planItem.CourseId).ToList();
                    
                    int plannedForGroup = 0;
                    int labSubgroupsUsed = groupCourseSubgroups.Count;

                    if (groupCourseSubgroups.Any())
                    {
                        plannedForGroup = labSessions * groupCourseSubgroups.Count;
                        result.PlannedPracticalDemand += plannedForGroup;
                    }
                    else
                        {
                        plannedForGroup = labSessions;
                        result.PlannedPracticalDemand += plannedForGroup;
                    }

                    string key = $"{tt.Id}_{planItem.CourseId}_{group.Id}";
                    int engineForGroup = engineCounts.ContainsKey(key) ? engineCounts[key] : 0;

                    if (plannedForGroup != engineForGroup)
                    {
                        result.MismatchDetails.Add(new PlannedVsEngineMismatchDetail
                        {
                            TimetableId = tt.Id,
                            TimetableName = tt.Name,
                            CourseCode = planItem.Course?.Code ?? "",
                            CourseName = planItem.Course?.NameAr ?? "",
                            ProgramName = tt.Program?.NameAr ?? "",
                            Group = group.Code,
                            EffectiveLabHours = planItem.EffectiveLabHours,
                            LabSubgroupsUsed = labSubgroupsUsed,
                            PlannedSessions = plannedForGroup,
                            EngineSessions = engineForGroup,
                            Difference = plannedForGroup - engineForGroup,
                            PossibleCause = plannedForGroup > engineForGroup ? "Course counted in plan but not generated fully in engine" : "Engine generated more sessions than planned (possible scope or subgroup count mismatch)"
                        });
                    }
                }
            }
        }

        result.PlannedVsEngineMismatch = result.PlannedPracticalDemand - result.EnginePracticalDemand;

        // 4. Capacity and conclusion calculations
        result.LabRoomsCount = await _db.Rooms.CountAsync(r => r.IsActive && r.Type == RoomType.Lab);
        result.StudioRoomsCount = await _db.Rooms.CountAsync(r => r.IsActive && r.Type == RoomType.Studio);
        result.ComputerLabRoomsCount = await _db.Rooms.CountAsync(r => r.IsActive && r.Type == RoomType.ComputerLab);
        
        result.LabCapacity = result.LabRoomsCount * result.SlotsPerRoom;
        result.StudioCapacity = result.StudioRoomsCount * result.SlotsPerRoom;
        result.ComputerLabCapacity = result.ComputerLabRoomsCount * result.SlotsPerRoom;
        result.TotalPracticalCompatibleCapacity = result.LabCapacity + result.StudioCapacity + result.ComputerLabCapacity;
        result.UsedPracticalCompatibleSlots = result.ScheduledInLabs + result.ScheduledInStudioOrComputerLab;
        result.RemainingPracticalCompatibleSlots = result.TotalPracticalCompatibleCapacity - result.UsedPracticalCompatibleSlots;

        result.UnscheduledRequiringLab = result.DetailedEntries.Count(u => u.Status == "Unscheduled" && 
                                                                           allUnscheduled.FirstOrDefault(x => x.Id == u.UnscheduledSessionId)?.RequiredRoomType == RoomType.Lab.ToString());

        if (result.UnscheduledPracticalSessions > 0)
        {
            if (result.UnscheduledRequiringLab > 0 && result.RemainingStudioSlots > 0)
            {
                result.Conclusion = $"Although {result.RemainingStudioSlots} Studio slots remain available, they cannot resolve the current unscheduled sessions because those sessions require Lab rooms.";
            }
            else if (result.TotalPracticalCompatibleCapacity >= result.EnginePracticalDemand)
            {
                result.Conclusion = $"There is enough total practical-compatible physical capacity, but {result.UnscheduledPracticalSessions} practical sessions remain unscheduled due to scheduling constraints (e.g., instructor availability, group conflicts, room intersections).";
            }
            else
            {
                result.Conclusion = $"There is a physical capacity shortage. The engine demands {result.EnginePracticalDemand} practical sessions, but only {result.TotalPracticalCompatibleCapacity} practical-compatible slots are available.";
            }

            result.SuggestedFixes.Clear();
            if (result.LabSpecificShortage > 0)
            {
                result.SuggestedFixes.Add("Add or activate one more Lab room.");
                result.SuggestedFixes.Add("Increase allowed Lab time slots or allowed days.");
                result.SuggestedFixes.Add("Review scheduled Lab sessions and move Studio-compatible courses from Lab to Studio.");
                result.SuggestedFixes.Add("Change practical room type from Lab to Studio only for courses where this is academically valid.");
                result.SuggestedFixes.Add("Use Manual Edit to rebalance Lab sessions.");
            }
            else
            {
                if (result.UnscheduledInstructorBusy > 0 || result.UnscheduledMissingInstructor > 0)
                    result.SuggestedFixes.Add("Add or reassign practical instructors, as instructor bottlenecks exist.");
                if (result.UnscheduledGroupBusy > 0)
                    result.SuggestedFixes.Add("Review lab subgroup splits or group scheduling limits (Group is busy all week).");
                if (result.UnscheduledNoIntersection > 0)
                    result.SuggestedFixes.Add("Move some sessions manually, or adjust instructor/group availability to create common free intersections.");
            }
        }
        else
        {
            result.Conclusion = "Labs and practical-compatible rooms are fully utilized successfully. All required practical sessions are scheduled.";
        }

        filter.Audit = result;
        return filter;
    }
}
