using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "Instructor")]
public class InstructorDashboardController : Controller
{
    private readonly AppDbContext _db;
    public InstructorDashboardController(AppDbContext db) { _db = db; }

    private async Task<Instructor?> GetCurrentInstructorAsync()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out var userId)) return null;
        return await _db.Instructors.Include(i => i.Department).FirstOrDefaultAsync(i => i.UserId == userId);
    }

    public async Task<IActionResult> Index()
    {
        var inst = await GetCurrentInstructorAsync();
        if (inst == null)
        {
            // Fallback if not linked properly
            return View("Error", new { Message = "Your user account is not linked to any instructor profile. Please contact the administrator." });
        }

        ViewBag.Instructor = inst;
        ViewBag.Semesters = await _db.Semesters.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.StartDate).ToListAsync();
        ViewBag.Colleges = await _db.Colleges.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.NameEn).ToListAsync();
        ViewBag.Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.NameEn).ToListAsync();
        ViewBag.TimeSlots = await _db.TimeSlots.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.OrderIndex).ToListAsync();

        if (inst.ProfileStatus == InstructorProfileStatus.PendingApproval || inst.ProfileStatus == InstructorProfileStatus.Approved)
        {
            var sub = await _db.InstructorProfileSubmissions
                .OrderByDescending(s => s.SubmittedAt)
                .FirstOrDefaultAsync(s => s.InstructorId == inst.Id && (s.Status == InstructorProfileStatus.PendingApproval || s.Status == InstructorProfileStatus.Approved));

            ViewBag.Submission = sub;
            if (sub != null)
            {
                ViewBag.SubSemester = sub.SemesterId.HasValue ? await _db.Semesters.FindAsync(sub.SemesterId) : null;
                var cIdsJson = string.IsNullOrEmpty(sub.CollegeIdsJson) ? "[]" : sub.CollegeIdsJson;
                var collIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(cIdsJson) ?? new List<int>();
                ViewBag.SubColleges = collIds.Any() ? await _db.Colleges.Where(c => collIds.Contains(c.Id)).ToListAsync() : new List<College>();

                var dIdsJson = string.IsNullOrEmpty(sub.DepartmentIdsJson) ? "[]" : sub.DepartmentIdsJson;
                var deptIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(dIdsJson) ?? new List<int>();
                if (sub.DepartmentId.HasValue && !deptIds.Contains(sub.DepartmentId.Value)) deptIds.Add(sub.DepartmentId.Value);
                ViewBag.SubDepartments = deptIds.Any() ? await _db.Departments.Where(d => deptIds.Contains(d.Id)).ToListAsync() : new List<Department>();

                var pIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(sub.ProgramIdsJson ?? "[]") ?? new List<int>();
                ViewBag.SubPrograms = pIds.Any() ? await _db.Programs.Where(p => pIds.Contains(p.Id)).ToListAsync() : new List<Domain.Entities.Program>();
                
                var cIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(sub.CourseIdsJson ?? "[]") ?? new List<int>();
                ViewBag.SubCourses = cIds.Any() ? await _db.Courses.Where(c => cIds.Contains(c.Id)).ToListAsync() : new List<Course>();

                var pyJson = string.IsNullOrEmpty(sub.ProgramYearsJson) ? "[]" : sub.ProgramYearsJson;
                ViewBag.SubProgramYears = System.Text.Json.JsonSerializer.Deserialize<List<ProgramYearSelectionDto>>(pyJson) ?? new List<ProgramYearSelectionDto>();
            }
        }
        
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> GetDepartments([FromBody] List<int> collegeIds)
    {
        if (collegeIds == null || !collegeIds.Any()) return Json(new List<object>());
        var depts = await _db.Departments.AsNoTracking()
            .Where(d => d.IsActive && d.CollegeId.HasValue && collegeIds.Contains(d.CollegeId.Value))
            .OrderBy(d => d.NameEn)
            .Select(d => new { d.Id, d.NameEn, d.Code })
            .ToListAsync();
        return Json(depts);
    }

    [HttpPost]
    public async Task<IActionResult> GetPrograms([FromBody] List<int> departmentIds)
    {
        if (departmentIds == null || !departmentIds.Any()) return Json(new List<object>());
        var programs = await _db.Programs.AsNoTracking()
            .Where(p => p.IsActive && p.DepartmentId.HasValue && departmentIds.Contains(p.DepartmentId.Value))
            .OrderBy(p => p.NameEn)
            .Select(p => new { p.Id, p.NameEn, p.Code, p.DurationYears })
            .ToListAsync();
        return Json(programs);
    }

    public class GetCoursesRequest
    {
        public int SemesterId { get; set; }
        public List<ProgramYearSelectionDto> Selections { get; set; } = new();
        public CourseType? PreferredCourseType { get; set; }
    }

    [HttpPost]
    public async Task<IActionResult> GetCourses([FromBody] GetCoursesRequest req)
    {
        if (req == null || req.Selections == null || !req.Selections.Any()) return Json(new List<object>());
        
        var query = _db.Courses.AsNoTracking().Include(c => c.CoursePrograms).Where(c => c.IsActive && (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == req.SemesterId)));
        var courses = await query.ToListAsync(); // In-memory filtering due to complex OR logic

        var filteredCourses = courses.Where(c => 
            c.CoursePrograms.Any(cp => 
                req.Selections.Any(sel => sel.ProgramId == cp.ProgramId && sel.Years.Contains(c.StudyYear))
            ) &&
            (!req.PreferredCourseType.HasValue || req.PreferredCourseType.Value == CourseType.Both || c.Type == req.PreferredCourseType.Value || c.Type == CourseType.Both)
        ).Select(c => new { c.Id, c.NameEn, c.NameAr, c.Code, c.Type, c.SessionsPerWeek, c.LectureHours, c.LabHours })
        .Distinct()
        .OrderBy(c => c.NameEn)
        .ToList();

        return Json(filteredCourses);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitProfile([FromBody] InstructorProfileSubmissionDto? dto)
    {
        if (dto == null) return BadRequest("Invalid submission payload.");

        var inst = await GetCurrentInstructorAsync();
        if (inst == null) return Unauthorized();

        if (inst.ProfileStatus == InstructorProfileStatus.PendingApproval)
            return BadRequest("You already have a pending submission.");

        var firstDeptId = dto.DepartmentIds?.FirstOrDefault();
        var submission = new InstructorProfileSubmission
        {
            InstructorId = inst.Id,
            SemesterId = dto.SemesterId,
            DepartmentId = firstDeptId.HasValue && firstDeptId.Value > 0 ? firstDeptId.Value : null,
            CollegeIdsJson = System.Text.Json.JsonSerializer.Serialize(dto.CollegeIds ?? new List<int>()),
            DepartmentIdsJson = System.Text.Json.JsonSerializer.Serialize(dto.DepartmentIds ?? new List<int>()),
            ProgramIdsJson = System.Text.Json.JsonSerializer.Serialize((dto.ProgramYears ?? new List<ProgramYearSelectionDto>()).Select(p => p.ProgramId).ToList()),
            ProgramYearsJson = System.Text.Json.JsonSerializer.Serialize(dto.ProgramYears ?? new List<ProgramYearSelectionDto>()),
            CourseIdsJson = System.Text.Json.JsonSerializer.Serialize(dto.CourseIds ?? new List<int>()),
            AvailabilityJson = System.Text.Json.JsonSerializer.Serialize(dto.AvailabilityCells ?? new List<AvailabilityCellDto>()),
            Status = InstructorProfileStatus.PendingApproval,
            SubmittedAt = DateTime.UtcNow
        };

        _db.InstructorProfileSubmissions.Add(submission);
        inst.ProfileStatus = InstructorProfileStatus.PendingApproval;
        if (dto.AcademicQualification.HasValue) 
        {
            inst.AcademicQualification = dto.AcademicQualification;
        }
        await _db.SaveChangesAsync();

        // Notify Admins and Coordinators
        var targetUsers = await _db.Users
            .Where(u => u.Role == UserRole.SystemAdministrator || u.Role == UserRole.AcademicCoordinator)
            .Select(u => u.Id)
            .ToListAsync();

        if (targetUsers.Any())
        {
            var notifications = targetUsers.Select(userId => new Notification
            {
                UserId = userId,
                Title = "New Instructor Profile",
                Message = $"Instructor '{inst.NameEn}' submitted their profile for approval.",
                IconClass = "bi-person-lines-fill text-info",
                LinkUrl = Url.Action("Index", "Instructors"),
                CreatedAt = DateTime.UtcNow
            });
            _db.Notifications.AddRange(notifications);
            await _db.SaveChangesAsync();
        }

        return Json(new { success = true });
    }
}

public class ProgramYearSelectionDto
{
    public int ProgramId { get; set; }
    public List<int> Years { get; set; } = new();
}

public class InstructorProfileSubmissionDto
{
    public int SemesterId { get; set; }
    public UniversityTimetablingSystem.Domain.Enums.AcademicQualification? AcademicQualification { get; set; }
    public List<int> CollegeIds { get; set; } = new();
    public List<int> DepartmentIds { get; set; } = new();
    public List<ProgramYearSelectionDto> ProgramYears { get; set; } = new();
    public List<int> CourseIds { get; set; } = new();
    public List<string> AvailabilityCells { get; set; } = new();
}
