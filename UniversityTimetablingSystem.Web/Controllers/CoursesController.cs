using System.Security.Claims;
using UniversityTimetablingSystem.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;
using UniversityTimetablingSystem.Web.Services;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class CoursesController : Controller
{
    private readonly AppDbContext _db;
    private readonly ICourseReportService _reports;
    private readonly IActivityLogService _audit;
    public CoursesController(AppDbContext db, ICourseReportService reports, IActivityLogService audit) { _db = db; _reports = reports; _audit = audit; }

    private async Task PopulateCourseFormLookupsAsync()
    {
        var current = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        ViewBag.CurrentSemester = current?.NameEn;
        ViewBag.Colleges = await _db.Colleges.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.NameEn).Select(c => new { c.Id, c.NameEn, c.Code }).ToListAsync();
        ViewBag.Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.NameEn).Select(d => new { d.Id, d.NameEn, d.Code, d.CollegeId }).ToListAsync();
        ViewBag.Programs = await _db.Programs.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.NameEn).Select(p => new { p.Id, p.NameEn, p.Code, p.DepartmentId, p.DurationYears }).ToListAsync();
        ViewBag.Semesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.IsCurrent).Select(s => new { s.Id, s.NameEn }).ToListAsync();
        ViewBag.Instructors = await _db.Instructors.AsNoTracking().Where(i => i.IsActive).OrderBy(i => i.NameEn).Select(i => new { i.Id, i.NameEn, i.Code }).ToListAsync();
        ViewBag.Groups = await _db.Groups.AsNoTracking().Where(g => g.IsActive).Select(g => new { g.Id, g.Name, g.Code, g.ProgramId }).ToListAsync();
    }

    public async Task<IActionResult> Index([FromQuery] CourseIndexFilterVm filter)
    {
        await PopulateCourseFormLookupsAsync();

        if (filter == null) filter = new CourseIndexFilterVm();
        if (filter.Page < 1) filter.Page = 1;
        if (filter.PageSize < 1) filter.PageSize = 25;

        var currentSem = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);

        var baseQuery = _db.Courses.AsNoTracking()
            .SelectMany(
                c => c.ProgramCoursePlanItems.DefaultIfEmpty(),
                (c, pi) => new { Course = c, PlanItem = pi }
            );

        var query = baseQuery;

        // 1. Search Text
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var q = filter.Search.Trim().ToLower();
            query = query.Where(x => 
                x.Course.Code.ToLower().Contains(q) || 
                x.Course.NameEn.ToLower().Contains(q) || 
                x.Course.NameAr.ToLower().Contains(q) ||
                (x.PlanItem != null && x.PlanItem.Program!.NameEn.ToLower().Contains(q)) ||
                (x.PlanItem != null && x.PlanItem.Program!.Code.ToLower().Contains(q)) ||
                (x.PlanItem != null && x.PlanItem.Semester != null && x.PlanItem.Semester.NameEn.ToLower().Contains(q)) ||
                x.Course.CourseInstructors.Any(ci => ci.Instructor!.NameEn.ToLower().Contains(q) || ci.Instructor.NameAr.ToLower().Contains(q) || ci.Instructor.Code.ToLower().Contains(q)) ||
                x.Course.CourseGroups.Any(cg => cg.Group!.Name.ToLower().Contains(q) || cg.Group.Code.ToLower().Contains(q)) ||
                x.Course.CoursePrograms.Any(cp => cp.Program!.NameEn.ToLower().Contains(q))
            );
        }

        // 2. Filters
        if (filter.ProgramId.HasValue && filter.ProgramId > 0)
            query = query.Where(x => (x.PlanItem != null && x.PlanItem.ProgramId == filter.ProgramId) || (x.PlanItem == null && x.Course.CoursePrograms.Any(cp => cp.ProgramId == filter.ProgramId)));
        
        if (filter.StudyYear.HasValue && filter.StudyYear > 0)
            query = query.Where(x => (x.PlanItem != null && x.PlanItem.StudyYear == filter.StudyYear) || (x.PlanItem == null && x.Course.StudyYear == filter.StudyYear));
        
        if (filter.SemesterId.HasValue && filter.SemesterId > 0)
            query = query.Where(x => (x.PlanItem != null && x.PlanItem.SemesterId == filter.SemesterId) || (x.PlanItem == null && x.Course.CourseSemesters.Any(cs => cs.SemesterId == filter.SemesterId)));
        
        if (filter.CourseType.HasValue)
        {
            if (filter.CourseType == CourseType.Both) query = query.Where(x => ((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) > 0) && ((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) > 0));
            else if (filter.CourseType == CourseType.Theory) query = query.Where(x => ((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) > 0) && ((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) == 0));
            else if (filter.CourseType == CourseType.Practical) query = query.Where(x => ((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) == 0) && ((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) > 0));
            else query = query.Where(x => x.Course.Type == filter.CourseType);
        }
        
        if (filter.InstructorId.HasValue && filter.InstructorId > 0)
            query = query.Where(x => x.Course.CourseInstructors.Any(ci => ci.InstructorId == filter.InstructorId));
        
        if (!string.IsNullOrWhiteSpace(filter.InstructorRole))
        {
            if (filter.InstructorRole == "Theory") query = query.Where(x => x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Theory || ci.SessionType == InstructorSessionType.Tutorial) || x.Course.AssignedInstructorId != null);
            if (filter.InstructorRole == "Practical") query = query.Where(x => x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Practical));
        }
        
        if (filter.GroupId.HasValue && filter.GroupId > 0)
            query = query.Where(x => x.Course.CourseGroups.Any(cg => cg.GroupId == filter.GroupId));
        
        if (filter.RoomType.HasValue)
            query = query.Where(x => (x.PlanItem != null ? (x.PlanItem.RequiredRoomType ?? x.Course.RequiredRoomType) : x.Course.RequiredRoomType) == filter.RoomType || (x.PlanItem != null ? (x.PlanItem.PracticalRoomType ?? x.Course.PracticalRoomType) : x.Course.PracticalRoomType) == filter.RoomType);
        
        if (filter.ActiveStatus == "Active") query = query.Where(x => x.Course.IsActive);
        if (filter.ActiveStatus == "Inactive") query = query.Where(x => !x.Course.IsActive);
        
        if (filter.LinkedGroupsStatus == "HasGroups") query = query.Where(x => x.Course.CourseGroups.Any());
        if (filter.LinkedGroupsStatus == "MissingGroups") query = query.Where(x => !x.Course.CourseGroups.Any());

        if (filter.InstructorAssignmentStatus == "MissingTheory") 
            query = query.Where(x => ((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) > 0) && !x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Theory || ci.SessionType == InstructorSessionType.Tutorial) && x.Course.AssignedInstructorId == null);
        if (filter.InstructorAssignmentStatus == "MissingPractical") 
            query = query.Where(x => ((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) > 0) && !x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Practical));

        if (filter.ScopeSource == "Official") query = query.Where(x => x.PlanItem != null);
        if (filter.ScopeSource == "Legacy") query = query.Where(x => x.PlanItem == null && x.Course.CoursePrograms.Any());

        if (filter.IssueFilter == "MissingRoomType")
            query = query.Where(x => (((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) > 0) && (x.PlanItem != null ? (x.PlanItem.RequiredRoomType ?? x.Course.RequiredRoomType) : x.Course.RequiredRoomType) == null) || (((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) > 0) && (x.PlanItem != null ? (x.PlanItem.PracticalRoomType ?? x.Course.PracticalRoomType) : x.Course.PracticalRoomType) == null));

        if (filter.IssueFilter == "WithIssues") 
            query = query.Where(x => (!x.Course.CourseGroups.Any()) || 
                                     (((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) > 0) && !x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Theory || ci.SessionType == InstructorSessionType.Tutorial) && x.Course.AssignedInstructorId == null) ||
                                     (((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) > 0) && !x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Practical)) ||
                                     ((x.PlanItem != null ? (x.PlanItem.SessionsPerWeek ?? x.Course.SessionsPerWeek) : x.Course.SessionsPerWeek) <= 0) || ((x.PlanItem != null ? (x.PlanItem.SessionDurationMinutes ?? x.Course.SessionDurationMinutes) : x.Course.SessionDurationMinutes) <= 0));
        
        if (filter.IssueFilter == "Ready")
            query = query.Where(x => x.Course.CourseGroups.Any() && 
                                     (((x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) + (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.LectureHours + x.Course.TutorialHours) == 0) || x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Theory || ci.SessionType == InstructorSessionType.Tutorial) || x.Course.AssignedInstructorId != null) &&
                                     (((x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours) == 0) || x.Course.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Practical)) &&
                                     ((x.PlanItem != null ? (x.PlanItem.SessionsPerWeek ?? x.Course.SessionsPerWeek) : x.Course.SessionsPerWeek) > 0) && ((x.PlanItem != null ? (x.PlanItem.SessionDurationMinutes ?? x.Course.SessionDurationMinutes) : x.Course.SessionDurationMinutes) > 0));

        filter.TotalCount = await query.CountAsync();

        // 3. Sort
        query = filter.SortBy switch
        {
            "Name" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.Course.NameEn) : query.OrderBy(x => x.Course.NameEn),
            "Program" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.PlanItem != null ? x.PlanItem.Program!.NameEn : x.Course.CoursePrograms.FirstOrDefault()!.Program!.NameEn) : query.OrderBy(x => x.PlanItem != null ? x.PlanItem.Program!.NameEn : x.Course.CoursePrograms.FirstOrDefault()!.Program!.NameEn),
            "StudyYear" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.PlanItem != null ? x.PlanItem.StudyYear : x.Course.StudyYear) : query.OrderBy(x => x.PlanItem != null ? x.PlanItem.StudyYear : x.Course.StudyYear),
            "Semester" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.PlanItem != null ? x.PlanItem.Semester!.NameEn : x.Course.CourseSemesters.FirstOrDefault()!.Semester!.NameEn) : query.OrderBy(x => x.PlanItem != null ? x.PlanItem.Semester!.NameEn : x.Course.CourseSemesters.FirstOrDefault()!.Semester!.NameEn),
            "GroupsCount" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.Course.CourseGroups.Count) : query.OrderBy(x => x.Course.CourseGroups.Count),
            "InstructorsCount" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.Course.CourseInstructors.Count) : query.OrderBy(x => x.Course.CourseInstructors.Count),
            "Status" => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.Course.IsActive) : query.OrderBy(x => x.Course.IsActive),
            _ => filter.SortDirection == "desc" ? query.OrderByDescending(x => x.Course.Code) : query.OrderBy(x => x.Course.Code)
        };

        // 4. Projection
        var projected = await query.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(x => new 
            {
                Course = new CourseIndexProjectionDto
                {
                    Id = x.Course.Id,
                    Code = x.Course.Code,
                    NameEn = x.Course.NameEn,
                    NameAr = x.Course.NameAr,
                    LectureHours = x.PlanItem != null ? (x.PlanItem.LectureHours ?? x.Course.LectureHours) : x.Course.LectureHours,
                    TutorialHours = x.PlanItem != null ? (x.PlanItem.TutorialHours ?? x.Course.TutorialHours) : x.Course.TutorialHours,
                    LabHours = x.PlanItem != null ? (x.PlanItem.LabHours ?? x.Course.LabHours) : x.Course.LabHours,
                    SessionsPerWeek = x.PlanItem != null ? (x.PlanItem.SessionsPerWeek ?? x.Course.SessionsPerWeek) : x.Course.SessionsPerWeek,
                    LabSessionsPerWeek = x.PlanItem != null ? (x.PlanItem.LabSessionsPerWeek ?? x.Course.LabSessionsPerWeek) : x.Course.LabSessionsPerWeek,
                    SessionDurationMinutes = x.PlanItem != null ? (x.PlanItem.SessionDurationMinutes ?? x.Course.SessionDurationMinutes) : x.Course.SessionDurationMinutes,
                    RequiredRoomType = x.PlanItem != null ? (x.PlanItem.RequiredRoomType ?? x.Course.RequiredRoomType) : x.Course.RequiredRoomType,
                    PracticalRoomType = x.PlanItem != null ? (x.PlanItem.PracticalRoomType ?? x.Course.PracticalRoomType) : x.Course.PracticalRoomType,
                    IsActive = x.Course.IsActive,
                    Type = x.Course.Type,
                    AssignedInstructorId = x.Course.AssignedInstructorId,
                    Programs = x.Course.CoursePrograms.Select(cp => new CourseIndexProgramDto { Code = cp.Program!.Code, NameEn = cp.Program.NameEn }),
                    PlanItems = x.Course.ProgramCoursePlanItems.Select(pi => new CourseIndexPlanItemDto { ProgramName = pi.Program!.NameEn, StudyYear = pi.StudyYear, SemesterName = pi.Semester != null ? pi.Semester.NameEn : "" }),
                    Groups = x.Course.CourseGroups.Select(cg => new CourseIndexGroupDto { Name = cg.Group!.Name, Code = cg.Group.Code, Section = cg.Group.Section, ProgramName = cg.Group.Program!.NameEn }),
                    Instructors = x.Course.CourseInstructors.Select(ci => new CourseIndexInstructorDto { InstructorId = ci.InstructorId, FullName = ci.Instructor!.NameEn, NameEn = ci.Instructor.NameEn, Code = ci.Instructor.Code, SessionType = ci.SessionType, IsActive = ci.Instructor.IsActive })
                },
                PlanItemContext = x.PlanItem != null ? new CourseIndexPlanItemDto { ProgramName = x.PlanItem.Program!.NameEn, StudyYear = x.PlanItem.StudyYear, SemesterName = x.PlanItem.Semester != null ? x.PlanItem.Semester.NameEn : "" } : null
            }).ToListAsync();

        var ids = projected.Select(x => x.Course.Id).Distinct().ToList();
        var ttIds = await _db.Timetables.AsNoTracking().Where(t => currentSem == null || t.SemesterId == currentSem.Id).Select(t => t.Id).ToListAsync();
        var scheduleEntries = await _db.ScheduleEntries.AsNoTracking().Where(e => ttIds.Contains(e.TimetableId) && ids.Contains(e.CourseId)).Select(e => new { e.CourseId, e.HasConflict }).ToListAsync();

        foreach (var pWrapper in projected)
        {
            var p = pWrapper.Course;
            var ce = scheduleEntries.Where(e => e.CourseId == p.Id).ToList();
            p.ScheduledEntriesCount = ce.Count;
            p.ConflictsCount = ce.Count(e => e.HasConflict);
        }

        // 5. Build final UI model and Match Summaries
        foreach (var pWrapper in projected)
        {
            var p = pWrapper.Course;
            var ctx = pWrapper.PlanItemContext;
            var item = new CourseIndexItemVm
            {
                Id = p.Id,
                Code = p.Code,
                NameEn = p.NameEn,
                NameAr = p.NameAr,
                LectureHours = p.LectureHours,
                TutorialHours = p.TutorialHours,
                PracticalHours = p.LabHours,
                TheorySessions = p.SessionsPerWeek,
                PracticalSessions = p.LabSessionsPerWeek,
                CourseType = p.Type,
                TheoryRoomType = p.RequiredRoomType,
                PracticalRoomType = p.PracticalRoomType,
                IsActive = p.IsActive,
                GroupsCount = p.Groups.Count()
            };

            var programsList = new List<string>();
            if (ctx != null) 
            {
                programsList.Add($"{ctx.ProgramName} (Y{ctx.StudyYear} {ctx.SemesterName})");
            } 
            else 
            {
                programsList.AddRange(p.Programs.Select(x => x.NameEn));
                if (!programsList.Any()) programsList.Add("-");
            }

            item.ProgramsSummary = string.Join(" / ", programsList);

            var insts = p.Instructors.ToList();
            item.InstructorsJson = System.Text.Json.JsonSerializer.Serialize(insts);

            // Match Summary
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var sq = filter.Search.Trim();
                foreach (var inst in p.Instructors) { if (inst.FullName.Contains(sq, StringComparison.OrdinalIgnoreCase) || inst.Code.Contains(sq, StringComparison.OrdinalIgnoreCase)) item.MatchSummaries.Add($"Matched Instructor: {inst.FullName} - {inst.SessionType}"); }
                foreach (var grp in p.Groups) { if (grp.Name.Contains(sq, StringComparison.OrdinalIgnoreCase) || grp.Code.Contains(sq, StringComparison.OrdinalIgnoreCase) || grp.Section.ToString().Contains(sq, StringComparison.OrdinalIgnoreCase)) item.MatchSummaries.Add($"Matched Group: {grp.Name}"); }
                if (ctx != null)
                {
                    if (ctx.ProgramName.Contains(sq, StringComparison.OrdinalIgnoreCase)) item.MatchSummaries.Add($"Matched Program: {ctx.ProgramName}");
                    if (ctx.SemesterName.Contains(sq, StringComparison.OrdinalIgnoreCase)) item.MatchSummaries.Add($"Matched Semester: {ctx.SemesterName}");
                }
                else
                {
                    foreach (var prg in p.Programs) { if (prg.NameEn.Contains(sq, StringComparison.OrdinalIgnoreCase) || prg.Code.Contains(sq, StringComparison.OrdinalIgnoreCase)) item.MatchSummaries.Add($"Matched Program: {prg.NameEn}"); }
                }
                if (p.NameEn.Contains(sq, StringComparison.OrdinalIgnoreCase) || p.NameAr.Contains(sq, StringComparison.OrdinalIgnoreCase) || p.Code.Contains(sq, StringComparison.OrdinalIgnoreCase)) item.MatchSummaries.Add("Matched Course details");
            }
            
            // Highlight Missing Room Type logic
            if (((p.LectureHours + p.TutorialHours) > 0 && p.RequiredRoomType == null)) {
                if (filter.IssueFilter == "MissingRoomType") item.MatchSummaries.Add("Matched Missing Room Type (Theory)");
            }
            if ((p.LabHours > 0 && p.PracticalRoomType == null)) {
                if (filter.IssueFilter == "MissingRoomType") item.MatchSummaries.Add("Matched Missing Room Type (Practical)");
            }

            item.MatchSummaries = item.MatchSummaries.Distinct().ToList();

            // Readiness
            int theoryHours = p.LectureHours + p.TutorialHours;
            bool hasTheoryInst = p.Instructors.Any(i => i.SessionType == InstructorSessionType.Theory || i.SessionType == InstructorSessionType.Tutorial) || p.AssignedInstructorId != null;
            bool hasPracInst = p.Instructors.Any(i => i.SessionType == InstructorSessionType.Practical);
            
            bool isUnassigned = !p.Programs.Any() && ctx == null;

            if (!isUnassigned)
            {
                if (theoryHours > 0 && !hasTheoryInst) item.Issues.Add("Missing Theory instructor");
                if (p.LabHours > 0 && !hasPracInst) item.Issues.Add("Missing Practical instructor");
                if (!p.Groups.Any()) item.Issues.Add("Missing groups");
                if (theoryHours > 0 && p.RequiredRoomType == null) item.Issues.Add("Missing Theory Room");
                if (p.LabHours > 0 && p.PracticalRoomType == null) item.Issues.Add("Missing Practical Room");
                if (p.SessionsPerWeek <= 0) item.Issues.Add("Sessions/week not set");
                if (p.SessionDurationMinutes <= 0) item.Issues.Add("Duration not set");
            }

            if (!p.IsActive) item.Status = "Inactive";
            else if (isUnassigned) item.Status = "Unassigned";
            else item.Status = item.Issues.Any() ? "Needs Data" : "Ready";
            item.HasConflicts = p.ConflictsCount > 0;
            
            var reqSessions = (Math.Max(1, p.SessionsPerWeek) + Math.Max(0, p.LabSessionsPerWeek)) * Math.Max(1, item.GroupsCount);
            item.UnscheduledSessions = Math.Max(0, reqSessions - p.ScheduledEntriesCount);
            item.CanDelete = p.ScheduledEntriesCount == 0;

            filter.Results.Add(item);
        }

        return View("Index", filter);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> DetailsPanel(int id)
    {
        var row = await _reports.GetByIdAsync(id);
        if (row == null) return NotFound();
        return PartialView("_DetailsPanel", row);
    }

    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var c = await _db.Courses.AsNoTracking()
            .Include(x => x.CourseGroups)
            .Include(x => x.CoursePrograms).ThenInclude(cp => cp.Program)
            .Include(x => x.CourseInstructors)
            .Include(x => x.CourseSemesters).ThenInclude(cs => cs.Semester)
            .Include(x => x.CourseColleges)
            .Include(x => x.CourseDepartments)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();

        var planItems = await _db.Set<ProgramCoursePlanItem>()
            .Include(p => p.Program)
            .Include(p => p.Semester)
            .Where(p => p.CourseId == id)
            .Select(p => new {
                programId = p.ProgramId,
                programName = p.Program!.NameEn,
                studyYear = p.StudyYear,
                semesterId = p.SemesterId,
                semesterName = p.Semester != null ? p.Semester.NameEn : "",
                lectureHours = p.LectureHours,
                tutorialHours = p.TutorialHours,
                practicalHours = p.LabHours,
                sessionsPerWeek = p.SessionsPerWeek,
                labSessionsPerWeek = p.LabSessionsPerWeek,
                sessionDurationHours = p.SessionDurationMinutes.HasValue ? p.SessionDurationMinutes.Value / 60 : (int?)null,
                theoryRoomType = p.RequiredRoomType.HasValue ? (int?)p.RequiredRoomType.Value : null,
                practicalRoomType = p.PracticalRoomType.HasValue ? (int?)p.PracticalRoomType.Value : null
            }).Cast<object>().ToListAsync();

        if (!planItems.Any() && c.CoursePrograms.Any())
        {
            foreach (var cp in c.CoursePrograms)
            {
                if (c.CourseSemesters.Any())
                {
                    foreach (var cs in c.CourseSemesters)
                    {
                        planItems.Add(new {
                            programId = cp.ProgramId,
                            programName = cp.Program!.NameEn,
                            studyYear = c.StudyYear,
                            semesterId = (int?)cs.SemesterId,
                            semesterName = cs.Semester!.NameEn,
                            lectureHours = (int?)c.LectureHours,
                            tutorialHours = (int?)c.TutorialHours,
                            practicalHours = (int?)c.LabHours,
                            sessionsPerWeek = (int?)c.SessionsPerWeek,
                            labSessionsPerWeek = (int?)c.LabSessionsPerWeek,
                            sessionDurationHours = c.SessionDurationMinutes > 0 ? (int?)(c.SessionDurationMinutes / 60) : null,
                            theoryRoomType = c.RequiredRoomType.HasValue ? (int?)c.RequiredRoomType.Value : null,
                            practicalRoomType = c.PracticalRoomType.HasValue ? (int?)c.PracticalRoomType.Value : null
                        });
                    }
                }
                else
                {
                    planItems.Add(new {
                        programId = cp.ProgramId,
                        programName = cp.Program!.NameEn,
                        studyYear = c.StudyYear,
                        semesterId = (int?)null,
                        semesterName = "",
                        lectureHours = (int?)c.LectureHours,
                        tutorialHours = (int?)c.TutorialHours,
                        practicalHours = (int?)c.LabHours,
                        sessionsPerWeek = (int?)c.SessionsPerWeek,
                        labSessionsPerWeek = (int?)c.LabSessionsPerWeek,
                        sessionDurationHours = c.SessionDurationMinutes > 0 ? (int?)(c.SessionDurationMinutes / 60) : null,
                        theoryRoomType = c.RequiredRoomType.HasValue ? (int?)c.RequiredRoomType.Value : null,
                        practicalRoomType = c.PracticalRoomType.HasValue ? (int?)c.PracticalRoomType.Value : null
                    });
                }
            }
        }

        // Infer College and Department IDs from Programs if not explicitly set
        var explicitCollegeIds = c.CourseColleges.Select(cc => cc.CollegeId).ToList();
        var explicitDepartmentIds = c.CourseDepartments.Select(cd => cd.DepartmentId).ToList();
        
        var programIdsFromCourse = c.CoursePrograms.Select(cp => cp.ProgramId).ToList();
        // Since planItems is a list of anonymous objects cast to object, we read it safely
        var programIdsFromPlan = await _db.Set<ProgramCoursePlanItem>().Where(p => p.CourseId == id).Select(p => p.ProgramId).ToListAsync();
        
        var allProgramIds = programIdsFromCourse.Union(programIdsFromPlan).Distinct().ToList();

        if (allProgramIds.Any())
        {
            var programDepts = await _db.Programs.AsNoTracking().Include(p => p.Department)
                .Where(p => allProgramIds.Contains(p.Id)).ToListAsync();
                
            foreach(var p in programDepts)
            {
                if (p.DepartmentId.HasValue && !explicitDepartmentIds.Contains(p.DepartmentId.Value))
                    explicitDepartmentIds.Add(p.DepartmentId.Value);
                if (p.Department != null && p.Department.CollegeId.HasValue && !explicitCollegeIds.Contains(p.Department.CollegeId.Value))
                    explicitCollegeIds.Add(p.Department.CollegeId.Value);
            }
        }

        var dbPlanItems = await _db.Set<ProgramCoursePlanItem>().Where(p => p.CourseId == id).ToListAsync();
        var maxEffectiveTheoryHours = dbPlanItems.Any() ? dbPlanItems.Max(p => (p.LectureHours ?? 0) + (p.TutorialHours ?? 0)) : (c.LectureHours + c.TutorialHours);
        var maxEffectivePracticalHours = dbPlanItems.Any() ? dbPlanItems.Max(p => p.LabHours ?? 0) : c.LabHours;
        var hasTheoryComponent = maxEffectiveTheoryHours > 0;
        var hasPracticalComponent = maxEffectivePracticalHours > 0;

        return Json(new {
            id = c.Id, code = c.Code, nameEn = c.NameEn, nameAr = c.NameAr,
            planItems = planItems,
            programLoadConfigs = planItems,
            hasTheoryComponent = hasTheoryComponent,
            hasPracticalComponent = hasPracticalComponent,
            maxEffectiveTheoryHours = maxEffectiveTheoryHours,
            maxEffectivePracticalHours = maxEffectivePracticalHours,
            programIds = c.CoursePrograms.Select(cp => cp.ProgramId).ToArray(),
            studyYear = c.StudyYear,
            semesterIds = c.CourseSemesters.Select(cs => cs.SemesterId).ToArray(), type = (int)c.Type,
            lectureHours = c.LectureHours, tutorialHours = c.TutorialHours, practicalHours = c.LabHours,
            theoryRoomType = c.RequiredRoomType.HasValue ? 
                (int)(c.RequiredRoomType.Value == UniversityTimetablingSystem.Domain.Enums.RoomType.TutorialRoom ? UniversityTimetablingSystem.Domain.Enums.RoomType.LectureHall : 
                      c.RequiredRoomType.Value == UniversityTimetablingSystem.Domain.Enums.RoomType.ComputerLab ? UniversityTimetablingSystem.Domain.Enums.RoomType.Lab : 
                      c.RequiredRoomType.Value) : (int?)null,
            practicalRoomType = c.PracticalRoomType.HasValue ? 
                (int)(c.PracticalRoomType.Value == UniversityTimetablingSystem.Domain.Enums.RoomType.TutorialRoom ? UniversityTimetablingSystem.Domain.Enums.RoomType.LectureHall : 
                      c.PracticalRoomType.Value == UniversityTimetablingSystem.Domain.Enums.RoomType.ComputerLab ? UniversityTimetablingSystem.Domain.Enums.RoomType.Lab : 
                      c.PracticalRoomType.Value) : (int?)null,
            collegeIds = explicitCollegeIds.ToArray(), departmentIds = explicitDepartmentIds.ToArray(),
            sessionsPerWeek = c.SessionsPerWeek, labSessionsPerWeek = c.LabSessionsPerWeek, sessionDurationHours = c.SessionDurationMinutes / 60,
            theoryInstructorIds = c.CourseInstructors.Where(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory).Select(ci => ci.InstructorId).ToArray(),
            practicalInstructorIds = c.CourseInstructors.Where(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical).Select(ci => ci.InstructorId).ToArray(),
            instructorIds = c.CourseInstructors.Select(ci => ci.InstructorId).ToArray(),
            requiresProjector = c.RequiresProjector, requiresComputers = c.RequiresComputers,
            isActive = c.IsActive,
            groupIds = c.CourseGroups.Select(cg => cg.GroupId).ToArray()
        });
    }

    private async Task<IActionResult> ReturnWithModalError(CourseFormViewModel m, string error)
    {
        TempData["Error"] = error;
        ViewBag.ShowCourseModal = true;
        ViewBag.CourseFormModel = m;
        return await Index(new CourseIndexFilterVm());
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CourseFormViewModel m, [FromServices] ICourseUsageGuardService guard)
    {
        if (!ModelState.IsValid) { return await ReturnWithModalError(m, string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)))); }
        
        if (m.TheoryRoomType.HasValue && !RoomTypeHelper.IsAllowedForNewInput(m.TheoryRoomType.Value))
        {
            return await ReturnWithModalError(m, "Invalid Theory Room Type selected.");
        }
        if (m.PracticalRoomType.HasValue && !RoomTypeHelper.IsAllowedForNewInput(m.PracticalRoomType.Value))
        {
            return await ReturnWithModalError(m, "Invalid Practical Room Type selected.");
        }

        if (m.PlanItems == null)
        {
            m.PlanItems = new List<CourseProgramPlanItemVm>();
        }

        if (m.PlanItems.Any(p => p.ProgramId <= 0 || p.StudyYear < 1 || p.StudyYear > 8))
        {
            return await ReturnWithModalError(m, "Invalid Program or Study Year in the Course Plan.");
        }

        var duplicates = m.PlanItems.GroupBy(p => new { p.ProgramId, p.StudyYear, p.SemesterId }).Any(g => g.Count() > 1);
        if (duplicates)
        {
            return await ReturnWithModalError(m, "Duplicate plan items (same Program, Study Year, and Semester) are not allowed.");
        }

        var validGroupCombos = m.PlanItems.Select(p => new { p.ProgramId, p.StudyYear, p.SemesterId }).Distinct().ToList();
        if (m.GroupIds != null && m.GroupIds.Any())
        {
            var groups = await _db.Groups.Where(g => m.GroupIds.Contains(g.Id)).ToListAsync();
            foreach (var g in groups)
            {
                if (!g.ProgramId.HasValue || !validGroupCombos.Any(vc => vc.ProgramId == g.ProgramId.Value && vc.StudyYear == g.Year && (!vc.SemesterId.HasValue || !g.SemesterId.HasValue || vc.SemesterId.Value == g.SemesterId.Value)))
                {
                    return await ReturnWithModalError(m, $"Selected student group '{g.Name}' is outside the selected academic scope (Program, Year, Semester).");
                }
            }
        }

        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var dup = await _db.Courses.AnyAsync(c => c.Code == code && (m.Id == null || c.Id != m.Id));
        if (dup) { return await ReturnWithModalError(m, $"Code '{code}' already exists."); }

        if (m.Id != null)
        {
            var lockedProgramIds = await guard.GetLockedProgramIdsForCourseAsync(m.Id.Value);
            if (lockedProgramIds.Any())
            {
                var oldCourse = await _db.Courses.Include(c => c.CourseInstructors).Include(c => c.CourseGroups).ThenInclude(cg => cg.Group).FirstOrDefaultAsync(c => c.Id == m.Id.Value);
                if (oldCourse == null) return NotFound();
                if (oldCourse.Code != code)
                {
                    return await ReturnWithModalError(m, "Cannot change Course Code because it is used in an active timetable.");
                }

                var oldTheoryInstructors = oldCourse.CourseInstructors.Where(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory).Select(ci => ci.InstructorId).ToHashSet();
                var oldPracticalInstructors = oldCourse.CourseInstructors.Where(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical).Select(ci => ci.InstructorId).ToHashSet();
                
                var submittedTheory = m.TheoryInstructorIds != null ? m.TheoryInstructorIds.ToHashSet() : new HashSet<int>();
                var submittedPractical = m.PracticalInstructorIds != null ? m.PracticalInstructorIds.ToHashSet() : new HashSet<int>();
                
                if (!oldTheoryInstructors.IsSubsetOf(submittedTheory))
                    return await ReturnWithModalError(m, "Cannot remove Theory Instructors because the course is used in an active timetable.");
                if (!oldPracticalInstructors.IsSubsetOf(submittedPractical))
                    return await ReturnWithModalError(m, "Cannot remove Practical Instructors because the course is used in an active timetable.");

                var oldPlanItems = await _db.Set<ProgramCoursePlanItem>().Where(p => p.CourseId == m.Id.Value).ToListAsync();
                foreach (var lockedPid in lockedProgramIds)
                {
                    var submittedItem = m.PlanItems.FirstOrDefault(p => p.ProgramId == lockedPid);
                    var oldItem = oldPlanItems.FirstOrDefault(p => p.ProgramId == lockedPid);

                    if (oldItem != null)
                    {
                        if (submittedItem == null)
                            return await ReturnWithModalError(m, "This program course configuration is locked because it is used in an active/resource-holding timetable.");
                        
                        if (submittedItem.LectureHours != oldItem.LectureHours ||
                            submittedItem.TutorialHours != oldItem.TutorialHours ||
                            submittedItem.PracticalHours != oldItem.LabHours ||
                            submittedItem.TheoryRoomType != oldItem.RequiredRoomType ||
                            submittedItem.PracticalRoomType != oldItem.PracticalRoomType ||
                            submittedItem.StudyYear != oldItem.StudyYear ||
                            submittedItem.SemesterId != oldItem.SemesterId)
                        {
                            return await ReturnWithModalError(m, "This program course configuration is locked because it is used in an active/resource-holding timetable.");
                        }
                    }

                    var lockedOldGroupIds = oldCourse.CourseGroups.Where(cg => cg.Group.ProgramId == lockedPid).Select(cg => cg.GroupId).ToHashSet();
                    var submittedGroupIdsForThisProgram = new HashSet<int>();
                    if (m.GroupIds != null)
                    {
                        var submittedGroups = await _db.Groups.Where(g => m.GroupIds.Contains(g.Id) && g.ProgramId == lockedPid).ToListAsync();
                        submittedGroupIdsForThisProgram = submittedGroups.Select(g => g.Id).ToHashSet();
                    }

                    if (!lockedOldGroupIds.SetEquals(submittedGroupIdsForThisProgram))
                    {
                        return await ReturnWithModalError(m, "Cannot change linked groups for a locked program course configuration.");
                    }
                }
            }
        }

        int globalTheoryHours = 0;
        int globalPracticalHours = 0;
        bool anyTheory = false;
        bool anyPractical = false;

        foreach (var item in m.PlanItems)
        {
            int itemTheoryHours = (item.LectureHours ?? 0) + (item.TutorialHours ?? 0);
            int itemPracticalHours = item.PracticalHours ?? 0;


            if (itemTheoryHours + itemPracticalHours <= 0)
            {
                return await ReturnWithModalError(m, $"At least one of Lecture, Tutorial, or Practical hours must be greater than 0 for program '{item.ProgramName}'.");
            }

            if (itemTheoryHours > 0)
            {
                anyTheory = true;
                if (!item.TheoryRoomType.HasValue)
                {
                    item.TheoryRoomType = UniversityTimetablingSystem.Domain.Enums.RoomType.LectureHall;
                    if (!RoomTypeHelper.IsAllowedForNewInput(item.TheoryRoomType.Value))
                    {
                        return await ReturnWithModalError(m, $"A Theory Room Type is required for program '{item.ProgramName}', but the default 'Lecture Hall' is not allowed for new inputs.");
                    }
                }
            }
            else
            {
                item.TheoryRoomType = null;
            }

            if (itemPracticalHours > 0)
            {
                anyPractical = true;
                if (!item.PracticalRoomType.HasValue)
                {
                    item.PracticalRoomType = UniversityTimetablingSystem.Domain.Enums.RoomType.Lab;
                    if (!RoomTypeHelper.IsAllowedForNewInput(item.PracticalRoomType.Value))
                    {
                        return await ReturnWithModalError(m, $"A Practical Room Type is required for program '{item.ProgramName}', but the default 'Lab' is not allowed for new inputs.");
                    }
                }
            }
            else
            {
                item.PracticalRoomType = null;
            }

            globalTheoryHours = Math.Max(globalTheoryHours, itemTheoryHours);
            globalPracticalHours = Math.Max(globalPracticalHours, itemPracticalHours);
        }

        if (anyTheory)
        {
            if (m.TheoryInstructorIds == null || !m.TheoryInstructorIds.Any())
            {
                return await ReturnWithModalError(m, "At least one Theory/Tutorial Instructor is required because one or more programs have theory hours.");
            }
        }
        else
        {
            m.TheoryInstructorIds = null;
        }

        if (anyPractical)
        {
            if (m.PracticalInstructorIds == null || !m.PracticalInstructorIds.Any())
            {
                return await ReturnWithModalError(m, "At least one Practical/Lab Instructor is required because one or more programs have practical hours.");
            }
        }
        else
        {
            m.PracticalInstructorIds = null;
        }

        var calculatedType = CourseType.Theory;
        if (anyTheory && !anyPractical) calculatedType = CourseType.Theory;
        else if (!anyTheory && anyPractical) calculatedType = CourseType.Practical;
        else if (anyTheory && anyPractical) calculatedType = CourseType.Both;

        int minStudyYear = m.PlanItems.Any() ? m.PlanItems.Min(p => p.StudyYear) : 1;

        // Fallback global values (used for legacy Course fields)
        int defaultLectureHours = 0;
        int defaultTutorialHours = 0;
        int defaultLabHours = 0;
        UniversityTimetablingSystem.Domain.Enums.RoomType? defaultTheoryRoom = null;
        UniversityTimetablingSystem.Domain.Enums.RoomType? defaultPracticalRoom = null;
        int defaultTheorySessions = 0;
        int defaultPracticalSessions = 0;
        int defaultSessionDuration = 120; // 2 hours

        if (m.PlanItems.Any())
        {
            var firstPlan = m.PlanItems.First();
            defaultLectureHours = firstPlan.LectureHours ?? 0;
            defaultTutorialHours = firstPlan.TutorialHours ?? 0;
            defaultLabHours = firstPlan.PracticalHours ?? 0;
            defaultTheoryRoom = firstPlan.TheoryRoomType;
            defaultPracticalRoom = firstPlan.PracticalRoomType;
            defaultTheorySessions = firstPlan.SessionsPerWeek ?? ((defaultLectureHours + defaultTutorialHours) > 0 ? (int)Math.Ceiling((defaultLectureHours + defaultTutorialHours) / 2.0) : 0);
            defaultPracticalSessions = firstPlan.LabSessionsPerWeek ?? (defaultLabHours > 0 ? (int)Math.Ceiling(defaultLabHours / 2.0) : 0);
            defaultSessionDuration = (firstPlan.SessionDurationHours ?? 2) * 60;
        }

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            Course c;
            object oldValues = null;
            if (m.Id == null)
            {
                c = new Course
                {
                    Code = code, NameEn = m.NameEn.Trim(), NameAr = m.NameAr.Trim(),
                    Type = calculatedType,
                    LectureHours = defaultLectureHours, TutorialHours = defaultTutorialHours, LabHours = defaultLabHours,
                    RequiredRoomType = defaultTheoryRoom,
                    PracticalRoomType = defaultPracticalRoom,
                    AssignedInstructorId = m.TheoryInstructorIds?.FirstOrDefault() ?? m.PracticalInstructorIds?.FirstOrDefault(),
                    RequiresProjector = m.RequiresProjector, RequiresComputers = m.RequiresComputers,
                    IsActive = m.IsActive,
                    SessionsPerWeek = defaultTheorySessions,
                    LabSessionsPerWeek = defaultPracticalSessions,
                    SessionDurationMinutes = defaultSessionDuration,
                    StudyYear = minStudyYear
                };
                _db.Courses.Add(c);
                await _db.SaveChangesAsync();
            }
            else
            {
                c = await _db.Courses
                    .Include(x => x.CourseGroups)
                    .Include(x => x.CoursePrograms)
                    .Include(x => x.CourseInstructors)
                    .Include(x => x.CourseSemesters)
                    .Include(x => x.CourseColleges)
                    .Include(x => x.CourseDepartments)
                    .FirstOrDefaultAsync(x => x.Id == m.Id.Value);
                if (c == null) return NotFound();

                oldValues = new { c.Code, c.NameEn, c.NameAr, c.Type, c.IsActive, c.LectureHours, c.LabHours, c.AssignedInstructorId, c.SessionsPerWeek, c.LabSessionsPerWeek, c.StudyYear };
                c.Code = code; c.NameEn = m.NameEn.Trim(); c.NameAr = m.NameAr.Trim();
                c.Type = calculatedType;
                c.LectureHours = defaultLectureHours; c.TutorialHours = defaultTutorialHours; c.LabHours = defaultLabHours;
                c.RequiredRoomType = defaultTheoryRoom;
                c.PracticalRoomType = defaultPracticalRoom;
                c.SessionsPerWeek = defaultTheorySessions;
                c.LabSessionsPerWeek = defaultPracticalSessions;
                c.SessionDurationMinutes = defaultSessionDuration;
                c.AssignedInstructorId = m.TheoryInstructorIds?.FirstOrDefault() ?? m.PracticalInstructorIds?.FirstOrDefault();
                c.RequiresProjector = m.RequiresProjector; c.RequiresComputers = m.RequiresComputers;
                c.IsActive = m.IsActive; c.StudyYear = minStudyYear;

                _db.CoursePrograms.RemoveRange(c.CoursePrograms);
                _db.CourseInstructors.RemoveRange(c.CourseInstructors);
                _db.CourseGroups.RemoveRange(c.CourseGroups);
                _db.CourseSemesters.RemoveRange(c.CourseSemesters);
                _db.CourseColleges.RemoveRange(c.CourseColleges);
                _db.CourseDepartments.RemoveRange(c.CourseDepartments);
                
                var oldPlanItems = await _db.Set<ProgramCoursePlanItem>().Where(p => p.CourseId == c.Id).ToListAsync();
                _db.Set<ProgramCoursePlanItem>().RemoveRange(oldPlanItems);

                // Force deletes to execute before inserts to avoid Unique Constraint violations in EF Core
                await _db.SaveChangesAsync();
            }

            foreach (var item in m.PlanItems)
            {
                _db.Set<ProgramCoursePlanItem>().Add(new ProgramCoursePlanItem
                {
                    CourseId = c.Id,
                    ProgramId = item.ProgramId,
                    StudyYear = item.StudyYear,
                    SemesterId = item.SemesterId,
                    IsActive = item.IsActive,
                    LectureHours = item.LectureHours,
                    TutorialHours = item.TutorialHours,
                    LabHours = item.PracticalHours,
                    SessionsPerWeek = item.SessionsPerWeek,
                    LabSessionsPerWeek = item.LabSessionsPerWeek,
                    SessionDurationMinutes = item.SessionDurationHours.HasValue ? item.SessionDurationHours.Value * 60 : null,
                    RequiredRoomType = item.TheoryRoomType,
                    PracticalRoomType = item.PracticalRoomType,
                    CreatedAt = DateTime.UtcNow
                });
            }

            foreach (var pid in m.PlanItems.Select(p => p.ProgramId).Distinct())
            {
                _db.CoursePrograms.Add(new CourseProgram { CourseId = c.Id, ProgramId = pid });
            }

            foreach (var sid in m.PlanItems.Where(p => p.SemesterId.HasValue).Select(p => p.SemesterId!.Value).Distinct())
            {
                _db.CourseSemesters.Add(new CourseSemester { CourseId = c.Id, SemesterId = sid });
            }

            if (m.TheoryInstructorIds != null)
                foreach (var iid in m.TheoryInstructorIds.Distinct())
                    _db.CourseInstructors.Add(new CourseInstructor { CourseId = c.Id, InstructorId = iid, SessionType = UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory, IsPrimary = false });

            if (m.PracticalInstructorIds != null)
                foreach (var iid in m.PracticalInstructorIds.Distinct())
                    _db.CourseInstructors.Add(new CourseInstructor { CourseId = c.Id, InstructorId = iid, SessionType = UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical, IsPrimary = false });

            if (m.GroupIds != null)
                foreach (var gid in m.GroupIds.Distinct())
                    _db.CourseGroups.Add(new CourseGroup { CourseId = c.Id, GroupId = gid });

            if (m.CollegeIds != null)
                foreach (var cid in m.CollegeIds.Distinct())
                    _db.CourseColleges.Add(new CourseCollege { CourseId = c.Id, CollegeId = cid });

            if (m.DepartmentIds != null)
                foreach (var did in m.DepartmentIds.Distinct())
                    _db.CourseDepartments.Add(new CourseDepartment { CourseId = c.Id, DepartmentId = did });

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            if (m.Id == null)
            {
                await _audit.LogCreateAsync("Courses", "Course", c.Id, c.NameEn, $"Created new course {c.NameEn}", new { c.Code, c.NameEn, c.NameAr, c.IsActive, c.Type });
                TempData["Success"] = "Course created.";
            }
            else
            {
                var newValues = new { c.Code, c.NameEn, c.NameAr, c.Type, c.IsActive, c.LectureHours, c.LabHours, c.AssignedInstructorId, c.SessionsPerWeek, c.LabSessionsPerWeek, c.StudyYear };
                await _audit.LogUpdateAsync("Courses", "Course", c.Id, c.NameEn, $"Updated course {c.NameEn}", oldValues, newValues);
                TempData["Success"] = "Course updated.";
            }

            if (m.ConfirmedInstructorOverlap)
            {
                await _audit.LogUpdateAsync("Courses", "Course", c.Id, c.NameEn, $"Course instructor overlap confirmed: Course {c.Code} has same instructor assigned to Theory/Tutorial and Practical/Lab.", null, null);
            }
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "An unexpected error occurred while saving the course. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    public class PlanItemDto
    {
        public int ProgramId { get; set; }
        public int StudyYear { get; set; }
        public int? SemesterId { get; set; }
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost]
    public async Task<IActionResult> GetGroupsByPlan([FromBody] List<PlanItemDto> plan)
    {
        if (plan == null || !plan.Any()) return Json(new object[0]);

        var query = _db.Groups.AsNoTracking()
            .Include(g => g.Program)
            .Where(g => g.IsActive && g.ProgramId.HasValue);
            
        var allGroups = await query.ToListAsync();

        var filtered = allGroups.Where(g => plan.Any(p => p.ProgramId == g.ProgramId && p.StudyYear == g.Year && (!p.SemesterId.HasValue || !g.SemesterId.HasValue || p.SemesterId.Value == g.SemesterId.Value)))
            .DistinctBy(g => g.Id)
            .OrderBy(g => g.ProgramId).ThenBy(g => g.Name)
            .Select(g => new {
                g.Id, g.Name, g.Code, g.ProgramId, g.StudentsCount, g.Year, g.Section,
                ProgramName = g.Program!.NameEn
            })
            .ToList();

        return Json(filtered);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> GetGroupsByPrograms(string programIds, string semesterIds, int? studyYear)
    {
        if (string.IsNullOrWhiteSpace(programIds)) return Json(new object[0]);
        var pids = programIds.Split(',').Select(x => int.TryParse(x, out var i) ? i : 0).Where(x => x > 0).ToList();
        if (!pids.Any()) return Json(new object[0]);

        var query = _db.Groups.AsNoTracking()
            .Where(g => g.IsActive && g.ProgramId != null && pids.Contains(g.ProgramId.Value));

        if (!string.IsNullOrWhiteSpace(semesterIds))
        {
            var sids = semesterIds.Split(',').Select(x => int.TryParse(x, out var i) ? i : 0).Where(x => x > 0).ToList();
            if (sids.Any()) query = query.Where(g => g.SemesterId.HasValue && sids.Contains(g.SemesterId.Value));
        }

        if (studyYear.HasValue && studyYear.Value > 0)
        {
            query = query.Where(g => g.Year == studyYear.Value);
        }

        var groups = await query
            .OrderBy(g => g.ProgramId).ThenBy(g => g.Name)
            .Select(g => new {
                g.Id, g.Name, g.Code, g.ProgramId, g.StudentsCount, g.Year, g.Section,
                ProgramName = g.Program!.NameEn
            }).ToListAsync();
        return Json(groups);
    }

    [HttpGet] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var c = await _db.Courses.FindAsync(id); if (c == null) return NotFound();
        c.IsActive = !c.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Courses", "Course", c.Id, c.NameEn, $"{(c.IsActive ? "Activated" : "Deactivated")} course {c.NameEn}");
        TempData["Success"] = c.IsActive ? "Course activated." : "Course deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, [FromServices] ICourseUsageGuardService guard)
    {
        var c = await _db.Courses.FindAsync(id); if (c == null) return NotFound();
        
        var guardResult = await guard.CanDeleteCourseAsync(id);
        if (!guardResult.CanProceed)
        { 
            TempData["Error"] = guardResult.BlockingReason; 
            return RedirectToAction(nameof(Index)); 
        }

        var cp = _db.CoursePrograms.Where(x => x.CourseId == id);
        _db.CoursePrograms.RemoveRange(cp);
        var ci = _db.CourseInstructors.Where(x => x.CourseId == id);
        _db.CourseInstructors.RemoveRange(ci);
        var cg = _db.CourseGroups.Where(x => x.CourseId == id);
        _db.CourseGroups.RemoveRange(cg);
        
        var cs = _db.CourseSemesters.Where(x => x.CourseId == id);
        _db.CourseSemesters.RemoveRange(cs);
        var cc = _db.CourseColleges.Where(x => x.CourseId == id);
        _db.CourseColleges.RemoveRange(cc);
        var cd = _db.CourseDepartments.Where(x => x.CourseId == id);
        _db.CourseDepartments.RemoveRange(cd);
        var planItems = _db.Set<ProgramCoursePlanItem>().Where(x => x.CourseId == id);
        _db.Set<ProgramCoursePlanItem>().RemoveRange(planItems);

        var oldValues = new { c.Code, c.NameEn, c.NameAr };
        _db.Courses.Remove(c); 
        await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Courses", "Course", id, c.NameEn, $"Deleted course {c.NameEn}", oldValues);
        
        TempData["Success"] = "Course deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> GetCourseUsageSummary(int id, [FromServices] ICourseUsageGuardService guard)
    {
        var result = await guard.CanDeleteCourseAsync(id);
        return Json(result);
    }

    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Courses.Unlink")) return Forbid();
        var schedCount = await _db.ScheduleEntries.CountAsync(e => e.CourseId == id);
        
        if (schedCount == 0) 
            return Content(@"<div class='p-3 text-center text-muted'>No scheduled entries found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This Course is scheduled in:
                <ul class='mb-0 mt-2'>
                    <li><strong>{schedCount}</strong> Schedule Entries</li>
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will permanently delete these scheduled entries from the timetable.</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Courses.Unlink")) return Forbid();
        var entries = await _db.ScheduleEntries.Where(e => e.CourseId == id).ToListAsync();
        int entriesCount = entries.Count;
        _db.ScheduleEntries.RemoveRange(entries);

        await _db.SaveChangesAsync();
        
        var c = await _db.Courses.FindAsync(id);
        await _audit.LogUnlinkAsync("Courses", "Course", id, c?.NameEn, $"Unlinked {entriesCount} schedule entries from course {c?.NameEn}");
        
        return Json(new { 
            success = true, 
            message = "Course successfully unlinked.",
            details = $"{entriesCount} Schedule Entry/Entries were removed."
        });
    }
}





