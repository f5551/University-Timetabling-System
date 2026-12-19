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

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class InstructorsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IInstructorReportService _reports;
    private readonly IActivityLogService _audit;
    private readonly IInstructorAssignmentService _assignments;
    public InstructorsController(AppDbContext db, IInstructorReportService reports, IActivityLogService audit, IInstructorAssignmentService assignments) 
    { 
        _db = db; 
        _reports = reports; 
        _audit = audit; 
        _assignments = assignments; 
    }

    public async Task<IActionResult> Index(string? q, string? status, string? active, int? departmentId, bool onlyIssues = false)
    {
        ViewBag.Q = q; ViewBag.SelectedStatus = status; ViewBag.SelectedActive = active;
        ViewBag.SelectedDepartmentId = departmentId; ViewBag.OnlyIssues = onlyIssues;
        ViewBag.Colleges = await _db.Colleges.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.NameEn).Select(c => new { c.Id, c.NameEn, c.Code }).ToListAsync();
        ViewBag.Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.NameEn)
            .Select(d => new { d.Id, d.NameEn, d.Code }).ToListAsync();
        ViewBag.TimeSlots = await _db.TimeSlots.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.OrderIndex).ToListAsync();
        ViewBag.Days = Enum.GetValues<DayOfWeekEnum>().Where(d => d != DayOfWeekEnum.Friday).ToList();
        return View(await _reports.GetReportAsync());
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
        var i = await _db.Instructors.AsNoTracking().Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
        if (i == null) return NotFound();

        var courseIds = await _db.CourseInstructors.Where(c => c.InstructorId == id).Select(c => c.CourseId).ToListAsync();
        var programIds = await _db.Courses.Where(c => courseIds.Contains(c.Id)).SelectMany(c => c.CoursePrograms).Select(cp => cp.ProgramId).Distinct().ToListAsync();
        var departmentIds = await _db.Programs.Where(p => programIds.Contains(p.Id) && p.DepartmentId.HasValue).Select(p => p.DepartmentId!.Value).Distinct().ToListAsync();
        var collegeIds = await _db.Departments.Where(d => departmentIds.Contains(d.Id)).Select(d => d.CollegeId).Distinct().ToListAsync();
        var availabilityCells = await _db.InstructorAvailability.Where(a => a.InstructorId == id && a.IsAvailable).Select(a => $"{(int)a.Day}_{a.TimeSlotId}").ToListAsync();

        return Json(new {
            id = i.Id, code = i.Code, nameEn = i.NameEn, nameAr = i.NameAr,
            title = i.Title, email = i.Email, phone = i.Phone,
            departmentId = i.DepartmentId ?? 0, maxHoursPerWeek = i.MaxHoursPerWeek, isActive = i.IsActive,
            type = (int)i.Type,
            academicQualification = i.AcademicQualification.HasValue ? (int)i.AcademicQualification.Value : (int?)null,
            username = i.User?.Username ?? "",
            collegeIds = collegeIds,
            departmentIds = departmentIds,
            programIds = programIds,
            courseIds = courseIds,
            availabilityCells = availabilityCells
        });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> InviteInstructor(InviteInstructorViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please fill all required fields correctly.";
            return RedirectToAction(nameof(Index));
        }

        var code = model.Code.Trim().ToUpperInvariant();
        if (await _db.Instructors.AnyAsync(i => i.Code == code))
        {
            TempData["Error"] = $"Instructor code '{code}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        var username = model.Username.Trim();
        if (await _db.Users.AnyAsync(u => u.Username == username))
        {
            TempData["Error"] = "Username is already taken.";
            return RedirectToAction(nameof(Index));
        }

        var user = new User
        {
            Username = username,
            FullName = model.NameEn.Trim(),
            Email = model.Email?.Trim(),
            Role = UserRole.Instructor,
            IsActive = true
        };
        var (hash, salt) = SeedData.HashPassword(model.Password);
        user.PasswordHash = hash;
        user.Salt = salt;

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var instructor = new Instructor
        {
            Code = code,
            NameEn = model.NameEn.Trim(),
            NameAr = model.NameAr.Trim(),
            Email = model.Email?.Trim(),
            IsActive = true,
            ProfileStatus = InstructorProfileStatus.NotEntered,
            UserId = user.Id
        };

        _db.Instructors.Add(instructor);
        await _db.SaveChangesAsync();

        await _audit.LogCreateAsync("Instructors", "Instructor", instructor.Id, instructor.NameEn, $"Invited instructor {instructor.NameEn}", new { instructor.Code, instructor.NameEn, instructor.Email });
        
        TempData["Success"] = $"Instructor account '{username}' created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(InstructorFormViewModel model)
    {
        if (!ModelState.IsValid)
        { TempData["Error"] = "Please fill all required fields."; return RedirectToAction(nameof(Index)); }
        
        var code = (model.Code ?? "").Trim().ToUpperInvariant();
        var dup = await _db.Instructors.AnyAsync(i => i.Code == code && (model.Id == null || i.Id != model.Id));
        if (dup) { TempData["Error"] = $"Code '{code}' already exists."; return RedirectToAction(nameof(Index)); }

        Instructor? i;
        bool isNew = false;
        if (model.Id.HasValue && model.Id.Value > 0)
        {
            i = await _db.Instructors.FirstOrDefaultAsync(x => x.Id == model.Id.Value);
            if (i == null) return NotFound();
        }
        else
        {
            isNew = true;
            i = new Instructor { ProfileStatus = InstructorProfileStatus.PendingApproval };
            _db.Instructors.Add(i);
        }

        var isUpdating = !isNew;
        var oldValues = isUpdating ? new { i.Code, i.NameEn, i.NameAr, i.Type, i.IsActive } : null;

        i.Code = code; i.NameEn = model.NameEn.Trim(); i.NameAr = model.NameAr.Trim();
        i.Title = model.Title?.Trim(); i.Email = model.Email?.Trim(); i.Phone = model.Phone?.Trim();
        i.Type = model.Type;
        if (isNew) {
            i.DepartmentId = model.DepartmentId > 0 ? model.DepartmentId : null;
            i.ProfileStatus = InstructorProfileStatus.Approved;
        } else {
            if (model.DepartmentId > 0) i.DepartmentId = model.DepartmentId;
        }
        
        i.MaxHoursPerWeek = model.MaxHoursPerWeek; i.IsActive = model.IsActive;
        i.AcademicQualification = model.AcademicQualification;

        try
        {
            await _db.SaveChangesAsync();

            // Reset assigned instructor on courses previously assigned to this instructor
            var previouslyAssignedCourses = await _db.Courses.Where(c => c.AssignedInstructorId == i.Id).ToListAsync();
            foreach (var c in previouslyAssignedCourses)
            {
                c.AssignedInstructorId = null;
            }

            var existingCourses = await _db.CourseInstructors.Where(c => c.InstructorId == i.Id).ToListAsync();
            _db.CourseInstructors.RemoveRange(existingCourses);
            if (model.CourseIds != null) {
                foreach (var cid in model.CourseIds)
                {
                    _db.CourseInstructors.Add(new CourseInstructor { InstructorId = i.Id, CourseId = cid });
                    var course = await _db.Courses.FindAsync(cid);
                    if (course != null)
                    {
                        course.AssignedInstructorId = i.Id;
                    }
                }
            }

            var existingAvail = await _db.InstructorAvailability.Where(a => a.InstructorId == i.Id).ToListAsync();
            _db.InstructorAvailability.RemoveRange(existingAvail);
            if (model.AvailabilityCells != null) {
                foreach (var cell in model.AvailabilityCells) {
                    var parts = cell.Split('_');
                    if (parts.Length == 2 && int.TryParse(parts[0], out var day) && int.TryParse(parts[1], out var slotId)) {
                        _db.InstructorAvailability.Add(new InstructorAvailability { InstructorId = i.Id, Day = (DayOfWeekEnum)day, TimeSlotId = slotId, IsAvailable = true });
                    }
                }
            }

            await _db.SaveChangesAsync();

            if (isNew) {
                await _audit.LogCreateAsync("Instructors", "Instructor", i.Id, i.NameEn, $"Created instructor {i.NameEn}", new { i.Code, i.NameEn, i.NameAr, i.IsActive });
            } else {
                var newValues = new { i.Code, i.NameEn, i.NameAr, i.Type, i.IsActive };
                await _audit.LogUpdateAsync("Instructors", "Instructor", i.Id, i.NameEn, $"Updated instructor {i.NameEn}", oldValues, newValues);
            }

            TempData["Success"] = model.Id.HasValue ? "Instructor updated successfully." : "Instructor added successfully.";
        }
        catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("IX_Instructors_Code") == true)
        { TempData["Error"] = "An instructor with this code already exists."; }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> GetPrograms(int departmentId)
    {
        var programs = await _db.Programs.AsNoTracking().Where(p => p.DepartmentId == departmentId && p.IsActive).OrderBy(p => p.NameEn).Select(p => new { p.Id, p.NameEn, p.Code }).ToListAsync();
        return Json(programs);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost]
    public async Task<IActionResult> GetDepartmentsByColleges([FromBody] List<int> collegeIds)
    {
        if (collegeIds == null || !collegeIds.Any()) return Json(new List<object>());
        var depts = await _db.Departments.AsNoTracking().Where(d => d.IsActive && d.CollegeId.HasValue && collegeIds.Contains(d.CollegeId.Value)).OrderBy(d => d.NameEn).Select(d => new { d.Id, d.NameEn, d.Code }).ToListAsync();
        return Json(depts);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost]
    public async Task<IActionResult> GetProgramsByDepartments([FromBody] List<int> departmentIds)
    {
        if (departmentIds == null || !departmentIds.Any()) return Json(new List<object>());
        var programs = await _db.Programs.AsNoTracking().Where(p => p.DepartmentId.HasValue && departmentIds.Contains(p.DepartmentId.Value) && p.IsActive).OrderBy(p => p.NameEn).Select(p => new { p.Id, p.NameEn, p.Code }).ToListAsync();
        return Json(programs);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost]
    public async Task<IActionResult> GetCourses([FromBody] List<int> programIds)
    {
        if (programIds == null || !programIds.Any()) return Json(new List<object>());
        var courses = await _db.Courses.AsNoTracking()
            .Include(c => c.CoursePrograms)
            .Where(c => c.IsActive && c.CoursePrograms.Any(cp => programIds.Contains(cp.ProgramId)))
            .Select(c => new { c.Id, c.NameEn, c.NameAr, c.Code, c.Type, c.SessionsPerWeek, c.LectureHours, c.LabHours })
            .Distinct()
            .OrderBy(c => c.NameEn)
            .ToListAsync();
        return Json(courses);
    }

    [HttpGet] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [HttpGet]
    public async Task<IActionResult> AvailabilityPanel(int id)
    {
        var instructor = await _db.Instructors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (instructor == null) return NotFound();
        var slots = await _db.TimeSlots.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.OrderIndex).ThenBy(t => t.StartTime)
            .ToListAsync();
        var existing = await _db.InstructorAvailability.AsNoTracking()
            .Where(a => a.InstructorId == id && a.IsAvailable)
            .Select(a => new { a.Day, a.TimeSlotId })
            .ToListAsync();
        var available = new HashSet<string>(existing.Select(e => $"{(int)e.Day}_{e.TimeSlotId}"));
        ViewBag.Instructor = instructor;
        ViewBag.TimeSlots = slots;
        ViewBag.Available = available;
        return PartialView("_AvailabilityPanel");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAvailability(int instructorId, string[]? cells)
    {
        var instructor = await _db.Instructors.FindAsync(instructorId);
        if (instructor == null) return NotFound();
        var existing = await _db.InstructorAvailability.Where(a => a.InstructorId == instructorId).ToListAsync();
        if (existing.Count > 0) _db.InstructorAvailability.RemoveRange(existing);
        if (cells != null)
        {
            foreach (var c in cells.Distinct())
            {
                if (string.IsNullOrWhiteSpace(c)) continue;
                var parts = c.Split('_');
                if (parts.Length != 2) continue;
                if (!int.TryParse(parts[0], out var dayVal)) continue;
                if (!int.TryParse(parts[1], out var slotId)) continue;
                if (!Enum.IsDefined(typeof(DayOfWeekEnum), dayVal)) continue;
                _db.InstructorAvailability.Add(new InstructorAvailability
                {
                    InstructorId = instructorId,
                    Day = (DayOfWeekEnum)dayVal,
                    TimeSlotId = slotId,
                    IsAvailable = true
                });
            }
        }
        await _db.SaveChangesAsync();
        await _audit.LogAsync("InstructorAvailability.Update", "Instructors", "Instructor", instructorId, instructor.NameEn, $"Updated availability for instructor {instructor.NameEn}");
        TempData["Success"] = $"Availability saved for {instructor.NameEn}.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var i = await _db.Instructors.FindAsync(id); if (i == null) return NotFound();
        i.IsActive = !i.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Instructors", "Instructor", i.Id, i.NameEn, $"{(i.IsActive ? "Activated" : "Deactivated")} instructor {i.NameEn}");
        TempData["Success"] = i.IsActive ? "Instructor activated." : "Instructor deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var i = await _db.Instructors.FindAsync(id); if (i == null) return NotFound();
        if (await _db.ScheduleEntries.AnyAsync(e => e.InstructorId == id) || await _db.Courses.AnyAsync(c => c.AssignedInstructorId == id))
        { TempData["Error"] = "Instructor has linked data. Deactivate instead."; return RedirectToAction(nameof(Index)); }
        if (i.UserId != null)
        {
            var user = await _db.Users.FindAsync(i.UserId);
            if (user != null) _db.Users.Remove(user);
        }
        var oldValues = new { i.Code, i.NameEn, i.NameAr };
        _db.Instructors.Remove(i); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Instructors", "Instructor", id, i.NameEn, $"Deleted instructor {i.NameEn}", oldValues);
        TempData["Success"] = "Instructor deleted.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> ReviewSubmission(int id, [FromServices] IPermissionService permSvc)
    {
        var instructor = await _db.Instructors
            .Include(i => i.Department)
            .Include(i => i.Availability)
            .Include(i => i.CourseInstructors).ThenInclude(ci => ci.Course).ThenInclude(c => c.CoursePrograms).ThenInclude(cp => cp.Program)
            .Include(i => i.User)
            .FirstOrDefaultAsync(i => i.Id == id);
            
        if (instructor == null)
        {
            TempData["Error"] = "Instructor not found.";
            return RedirectToAction(nameof(Index));
        }

        // Security check
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int userId)) return Forbid();
        
        // Cannot review own submission
        if (instructor.UserId == userId)
        {
            TempData["Error"] = "You cannot review your own profile submission.";
            return RedirectToAction(nameof(Index));
        }
        
        bool isAuthorized = User.IsInRole("SystemAdministrator") || 
                             User.IsInRole("AcademicCoordinator") ||
                             await permSvc.HasPermissionAsync(userId, "Instructors.ReviewSubmission");
        if (!isAuthorized) return Forbid();

        var sub = await _db.InstructorProfileSubmissions
            .Include(s => s.Instructor)
            .OrderByDescending(s => s.SubmittedAt)
            .FirstOrDefaultAsync(s => s.InstructorId == id && (s.Status == InstructorProfileStatus.PendingApproval || s.Status == InstructorProfileStatus.Approved));

        bool isFallback = false;
        if (sub == null)
        {
            isFallback = true;
            // Build fallback submission
            var activeSemester = await _db.Semesters.FirstOrDefaultAsync(s => s.IsActive && s.Status == SemesterStatus.Current);
            sub = new InstructorProfileSubmission
            {
                Id = 0,
                InstructorId = instructor.Id,
                Instructor = instructor,
                DepartmentId = instructor.DepartmentId,
                SemesterId = activeSemester?.Id,
                Semester = activeSemester,
                Status = instructor.ProfileStatus, // fallback status
                SubmittedAt = DateTime.MinValue,
                AvailabilityJson = System.Text.Json.JsonSerializer.Serialize(
                    instructor.Availability.Where(a => a.IsAvailable).Select(a => $"{(int)a.Day}_{a.TimeSlotId}").ToList()
                ),
                CourseIdsJson = System.Text.Json.JsonSerializer.Serialize(
                    instructor.CourseInstructors.Select(ci => ci.CourseId).ToList()
                )
            };
        }

        ViewBag.IsFallback = isFallback;
        ViewBag.Department = sub.DepartmentId.HasValue ? await _db.Departments.FindAsync(sub.DepartmentId) : null;
        
        var pIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(sub.ProgramIdsJson ?? "[]") ?? new List<int>();
        ViewBag.Programs = !string.IsNullOrEmpty(sub.ProgramIdsJson) ? await _db.Programs.Where(p => pIds.Contains(p.Id)).ToListAsync() : new List<Domain.Entities.Program>();
        
        var cIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(sub.CourseIdsJson ?? "[]") ?? new List<int>();
        ViewBag.Courses = !string.IsNullOrEmpty(sub.CourseIdsJson) ? await _db.Courses.Include(c => c.CoursePrograms).ThenInclude(cp => cp.Program).Include(c => c.AssignedInstructor).Where(c => cIds.Contains(c.Id)).ToListAsync() : new List<Course>();
        ViewBag.Slots = await _db.TimeSlots.OrderBy(t => t.OrderIndex).ToListAsync();

        // Load officially assigned courses
        ViewBag.AssignedCourses = await _assignments.GetOfficialAssignedCoursesAsync(id, sub.SemesterId);

        var candidateCounts = new Dictionary<int, int>();
        var allOtherSubs = await _db.InstructorProfileSubmissions
            .Where(s => s.InstructorId != id && s.CourseIdsJson != null)
            .Select(s => new { s.InstructorId, s.CourseIdsJson })
            .ToListAsync();
            
        foreach (var cid in cIds)
        {
            int count = 0;
            foreach (var otherSub in allOtherSubs)
            {
                var otherCourseIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(otherSub.CourseIdsJson ?? "[]");
                if (otherCourseIds != null && otherCourseIds.Contains(cid))
                {
                    count++;
                }
            }
            candidateCounts[cid] = count;
        }
        ViewBag.CandidateCounts = candidateCounts;
        
        return View(sub);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveSubmission(int id, List<int> ApprovedCourseIds, [FromServices] IPermissionService permSvc, int instructorId = 0)
    {
        // Security check
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int userId)) return Forbid();
        
        bool isAuthorized = User.IsInRole("SystemAdministrator") || 
                             User.IsInRole("AcademicCoordinator") ||
                             await permSvc.HasPermissionAsync(userId, "Instructors.ReviewSubmission");
        if (!isAuthorized) return Forbid();

        Instructor? instructor = null;
        InstructorProfileSubmission? sub = null;
        if (id > 0)
        {
            sub = await _db.InstructorProfileSubmissions.Include(s => s.Instructor).FirstOrDefaultAsync(s => s.Id == id);
            if (sub != null)
            {
                instructor = sub.Instructor;
                sub.Status = InstructorProfileStatus.Approved;
                if (sub.DepartmentId.HasValue) instructor.DepartmentId = sub.DepartmentId;
            }
        }

        if (instructor == null && instructorId > 0)
        {
            instructor = await _db.Instructors.FindAsync(instructorId);
        }

        if (instructor == null) return NotFound();
        
        // Cannot review/approve own profile
        if (instructor.UserId == userId)
        {
            TempData["Error"] = "You cannot approve your own profile.";
            return RedirectToAction(nameof(Index));
        }

        instructor.ProfileStatus = InstructorProfileStatus.Approved;

        // Apply courses
        var existingCourseIds = await _db.CourseInstructors
            .Where(c => c.InstructorId == instructor.Id)
            .Select(c => c.CourseId)
            .ToListAsync();

        if (ApprovedCourseIds != null)
        {
            foreach (var cid in ApprovedCourseIds)
            {
                if (!existingCourseIds.Contains(cid))
                {
                    _db.CourseInstructors.Add(new CourseInstructor { InstructorId = instructor.Id, CourseId = cid });
                }
                
                var course = await _db.Courses.FindAsync(cid);
                if (course != null && course.AssignedInstructorId != instructor.Id) 
                {
                    // If it was assigned to someone else, remove it from their CourseInstructors
                    if (course.AssignedInstructorId.HasValue)
                    {
                        var oldInstructorLink = await _db.CourseInstructors
                            .FirstOrDefaultAsync(ci => ci.CourseId == cid && ci.InstructorId == course.AssignedInstructorId.Value);
                        if (oldInstructorLink != null)
                        {
                            _db.CourseInstructors.Remove(oldInstructorLink);
                        }
                    }
                    course.AssignedInstructorId = instructor.Id;
                }
            }
            
            if (sub != null)
            {
                sub.CourseIdsJson = System.Text.Json.JsonSerializer.Serialize(ApprovedCourseIds);
            }
        }

        // Apply availability if it came from the submission
        if (sub != null && !string.IsNullOrEmpty(sub.AvailabilityJson))
        {
            var availList = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sub.AvailabilityJson) ?? new List<string>();
            var existingAvail = await _db.InstructorAvailability.Where(a => a.InstructorId == instructor.Id).ToListAsync();
            _db.InstructorAvailability.RemoveRange(existingAvail);
            foreach (var cell in availList)
            {
                var parts = cell.Split('_');
                if (parts.Length == 2 && int.TryParse(parts[0], out var day) && int.TryParse(parts[1], out var slotId))
                {
                    _db.InstructorAvailability.Add(new InstructorAvailability { InstructorId = instructor.Id, Day = (DayOfWeekEnum)day, TimeSlotId = slotId, IsAvailable = true });
                }
            }
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync("InstructorProfile.Approve", "Instructors", "Instructor", instructor.Id, instructor.NameEn, $"Approved profile for instructor {instructor.NameEn}");
        TempData["Success"] = "Instructor profile approved and applied.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectSubmission(int id, [FromServices] IPermissionService permSvc, int instructorId = 0)
    {
        // Security check
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int userId)) return Forbid();
        
        bool isAuthorized = User.IsInRole("SystemAdministrator") || 
                             User.IsInRole("AcademicCoordinator") ||
                             await permSvc.HasPermissionAsync(userId, "Instructors.ReviewSubmission");
        if (!isAuthorized) return Forbid();

        Instructor? instructor = null;
        InstructorProfileSubmission? sub = null;
        if (id > 0)
        {
            sub = await _db.InstructorProfileSubmissions.Include(s => s.Instructor).FirstOrDefaultAsync(s => s.Id == id);
            if (sub != null)
            {
                instructor = sub.Instructor;
                sub.Status = InstructorProfileStatus.Rejected;
            }
        }

        if (instructor == null && instructorId > 0)
        {
            instructor = await _db.Instructors.FindAsync(instructorId);
        }

        if (instructor == null) return NotFound();
        
        // Cannot reject own profile
        if (instructor.UserId == userId)
        {
            TempData["Error"] = "You cannot reject your own profile.";
            return RedirectToAction(nameof(Index));
        }

        instructor.ProfileStatus = InstructorProfileStatus.Rejected;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("InstructorProfile.Reject", "Instructors", "Instructor", instructor.Id, instructor.NameEn, $"Rejected profile for instructor {instructor.NameEn}");
        TempData["Success"] = "Instructor profile rejected.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> GetCourseCandidates(int courseId, int currentInstructorId)
    {
        var course = await _db.Courses.FindAsync(courseId);
        if (course == null) return Content("<div class='alert alert-danger'>Course not found.</div>", "text/html");

        // Find all submissions containing this course
        var allSubs = await _db.InstructorProfileSubmissions
            .Include(s => s.Instructor)
                .ThenInclude(i => i.Department)
            .Where(s => s.CourseIdsJson != null && s.InstructorId != currentInstructorId)
            .ToListAsync();

        var candidates = new List<Instructor>();
        foreach (var sub in allSubs)
        {
            var cIds = System.Text.Json.JsonSerializer.Deserialize<List<int>>(sub.CourseIdsJson ?? "[]");
            if (cIds != null && cIds.Contains(courseId))
            {
                candidates.Add(sub.Instructor!);
            }
        }

        if (!candidates.Any()) 
            return Content("<div class='alert alert-info'>No other candidates have requested this course.</div>", "text/html");

        var html = "<div class='table-responsive'><table class='table align-middle'><thead><tr><th>Instructor</th><th>Qualification</th><th>Load/Max</th><th>Department</th></tr></thead><tbody>";
        foreach(var inst in candidates)
        {
            var rank = System.Net.WebUtility.HtmlEncode(inst.AcademicQualification?.ToString() ?? "-");
            var nameEn = System.Net.WebUtility.HtmlEncode(inst.NameEn ?? "");
            var code = System.Net.WebUtility.HtmlEncode(inst.Code ?? "");
            var nameAr = System.Net.WebUtility.HtmlEncode(inst.NameAr ?? "");
            var deptName = System.Net.WebUtility.HtmlEncode(inst.Department?.NameEn ?? "-");
            var assignedCourses = await _db.CourseInstructors.CountAsync(ci => ci.InstructorId == inst.Id);
            html += $@"<tr>
                        <td>
                            <div class='fw-bold'>{nameEn} <span class='badge bg-light text-dark border ms-1'>{code}</span></div>
                            <div class='small text-muted'>{nameAr}</div>
                        </td>
                        <td><span class='badge bg-soft-primary text-primary'>{rank}</span></td>
                        <td>{assignedCourses} / {inst.MaxHoursPerWeek}</td>
                        <td>{deptName}</td>
                       </tr>";
        }
        html += "</tbody></table></div>";

        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Instructors.Unlink")) return Forbid();

        var schedCount = await _db.ScheduleEntries.CountAsync(e => e.InstructorId == id);
        var coursesCount = await _db.CourseInstructors.CountAsync(ci => ci.InstructorId == id);
        
        if (schedCount == 0 && coursesCount == 0) 
            return Content(@"<div class='p-3 text-center text-muted'>No linked data found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This Instructor is linked to:
                <ul class='mb-0 mt-2'>
                    {(coursesCount > 0 ? $"<li><strong>{coursesCount}</strong> Courses</li>" : "")}
                    {(schedCount > 0 ? $"<li><strong>{schedCount}</strong> Schedule Entries</li>" : "")}
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will unassign this instructor from courses and permanently delete their scheduled entries.</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Instructors.Unlink")) return Forbid();

        var courses = await _db.CourseInstructors.Where(ci => ci.InstructorId == id).ToListAsync();
        int coursesCount = courses.Count;
        _db.CourseInstructors.RemoveRange(courses);

        var entries = await _db.ScheduleEntries.Where(e => e.InstructorId == id).ToListAsync();
        int entriesCount = entries.Count;
        _db.ScheduleEntries.RemoveRange(entries);

        await _db.SaveChangesAsync();
        
        var i = await _db.Instructors.FindAsync(id);
        await _audit.LogUnlinkAsync("Instructors", "Instructor", id, i?.NameEn, $"Unlinked {coursesCount} course(s) and {entriesCount} schedule entries from instructor {i?.NameEn}");
        
        return Json(new { 
            success = true, 
            message = "Instructor successfully unlinked.",
            details = $"{coursesCount} Course(s) unassigned and {entriesCount} Schedule Entry/Entries removed."
        });
    }
}





