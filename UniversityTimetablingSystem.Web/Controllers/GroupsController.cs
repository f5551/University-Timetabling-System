using System.Security.Claims;
using UniversityTimetablingSystem.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class GroupsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IStudentGroupReportService _reports;
    private readonly IActivityLogService _audit;
    public GroupsController(AppDbContext db, IStudentGroupReportService reports, IActivityLogService audit) { _db = db; _reports = reports; _audit = audit; }

    public async Task<IActionResult> Index(string? q, string? status, string? active, int? programId, int? semesterId, bool onlyIssues = false)
    {
        ViewBag.Q = q; ViewBag.SelectedStatus = status; ViewBag.SelectedActive = active;
        ViewBag.SelectedProgramId = programId; ViewBag.SelectedSemesterId = semesterId; ViewBag.OnlyIssues = onlyIssues;
        ViewBag.Programs = await _db.Programs.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.NameEn).Select(p => new { p.Id, p.NameEn, p.Code }).ToListAsync();
        ViewBag.Semesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.IsCurrent).Select(s => new { s.Id, s.NameEn }).ToListAsync();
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
        var g = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (g == null) return NotFound();

        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
        var isLocked = await _db.TimetableGroupSnapshots
            .Include(s => s.Timetable)
            .AnyAsync(s => s.StudentGroupId == id && s.Timetable != null && resourceHoldingStatuses.Contains(s.Timetable.Status));

        return Json(new {
            id = g.Id, code = g.Code, name = g.Name,
            programId = g.ProgramId ?? 0, semesterId = g.SemesterId ?? 0,
            year = g.Year, section = g.Section, studentsCount = g.StudentsCount, isActive = g.IsActive,
            isLocked
        });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(GroupFormViewModel m)
    {
        if (!ModelState.IsValid) { TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage))); return RedirectToAction(nameof(Index)); }
        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var dup = await _db.Groups.AnyAsync(g => g.Code == code && (m.Id == null || g.Id != m.Id));
        if (dup) { TempData["Error"] = $"Code '{code}' already exists."; return RedirectToAction(nameof(Index)); }
        if (m.Id == null)
        {
            var newGroup = new Group { Code = code, Name = m.Name.Trim(), ProgramId = m.ProgramId, SemesterId = m.SemesterId, Year = m.Year, Section = m.Section, StudentsCount = m.StudentsCount, IsActive = m.IsActive };
            _db.Groups.Add(newGroup);
            await _db.SaveChangesAsync(); 
            await _audit.LogCreateAsync("Student Groups", "Group", newGroup.Id, newGroup.Name, $"Created new student group {newGroup.Name}", new { newGroup.Code, newGroup.Name, newGroup.IsActive, newGroup.Year, newGroup.Section });
            TempData["Success"] = "Group created.";
        }
        else
        {
            var g = await _db.Groups.FindAsync(m.Id.Value); if (g == null) return NotFound();
            var oldValues = new { g.Code, g.Name, g.ProgramId, g.SemesterId, g.Year, g.Section, g.StudentsCount, g.IsActive };

            var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
            var isLocked = await _db.TimetableGroupSnapshots
                .Include(s => s.Timetable)
                .AnyAsync(s => s.StudentGroupId == g.Id && s.Timetable != null && resourceHoldingStatuses.Contains(s.Timetable.Status));

            if (isLocked)
            {
                // Only allow updating non-academic fields
                g.Name = m.Name.Trim();
                g.StudentsCount = m.StudentsCount;
                g.IsActive = m.IsActive;
            }
            else
            {
                g.Code = code; g.Name = m.Name.Trim(); g.ProgramId = m.ProgramId; g.SemesterId = m.SemesterId;
                g.Year = m.Year; g.Section = m.Section; g.StudentsCount = m.StudentsCount; g.IsActive = m.IsActive;
            }

            await _db.SaveChangesAsync(); 
            var newValues = new { g.Code, g.Name, g.ProgramId, g.SemesterId, g.Year, g.Section, g.StudentsCount, g.IsActive };
            await _audit.LogUpdateAsync("Student Groups", "Group", g.Id, g.Name, $"Updated student group {g.Name}", oldValues, newValues);
            TempData["Success"] = "Group updated.";
        }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var g = await _db.Groups.FindAsync(id); if (g == null) return NotFound();
        g.IsActive = !g.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Student Groups", "Group", g.Id, g.Name, $"{(g.IsActive ? "Activated" : "Deactivated")} student group {g.Name}");
        TempData["Success"] = g.IsActive ? "Group activated." : "Group deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var g = await _db.Groups.FindAsync(id); if (g == null) return NotFound();
        if (await _db.ScheduleEntries.AnyAsync(e => e.GroupId == id) || await _db.CourseGroups.AnyAsync(cg => cg.GroupId == id))
        { TempData["Error"] = "Group has linked data. Deactivate instead."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { g.Code, g.Name };
        _db.Groups.Remove(g); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Student Groups", "Group", id, g.Name, $"Deleted student group {g.Name}", oldValues);
        TempData["Success"] = "Group deleted.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Groups.Unlink")) return Forbid();

        var schedCount = await _db.ScheduleEntries.CountAsync(e => e.GroupId == id);
        var coursesCount = await _db.CourseGroups.CountAsync(cg => cg.GroupId == id);
        
        if (schedCount == 0 && coursesCount == 0) 
            return Content(@"<div class='p-3 text-center text-muted'>No linked data found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This Group is linked to:
                <ul class='mb-0 mt-2'>
                    {(coursesCount > 0 ? $"<li><strong>{coursesCount}</strong> Courses</li>" : "")}
                    {(schedCount > 0 ? $"<li><strong>{schedCount}</strong> Schedule Entries</li>" : "")}
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will unassign this group from courses and permanently delete its scheduled entries.</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Groups.Unlink")) return Forbid();

        var courses = await _db.CourseGroups.Where(cg => cg.GroupId == id).ToListAsync();
        int coursesCount = courses.Count;
        _db.CourseGroups.RemoveRange(courses);

        var entries = await _db.ScheduleEntries.Where(e => e.GroupId == id).ToListAsync();
        int entriesCount = entries.Count;
        _db.ScheduleEntries.RemoveRange(entries);

        await _db.SaveChangesAsync();
        
        var g = await _db.Groups.FindAsync(id);
        await _audit.LogUnlinkAsync("Student Groups", "Group", id, g?.Name, $"Unlinked {coursesCount} course(s) and {entriesCount} schedule entries from student group {g?.Name}");
        
        return Json(new { 
            success = true, 
            message = "Group successfully unlinked.",
            details = $"{coursesCount} Course(s) unassigned and {entriesCount} Schedule Entry/Entries removed."
        });
    }

    [HttpGet]
    public async Task<IActionResult> BulkSetup()
    {
        ViewBag.Programs = await _db.Programs.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.NameEn).Select(p => new { p.Id, p.NameEn, p.Code }).ToListAsync();
        ViewBag.Semesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.IsCurrent).Select(s => new { s.Id, s.NameEn, Order = (int)s.Type }).ToListAsync();
        return View(new BulkGroupSetupRequest());
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewBulkSetup([FromBody] BulkGroupSetupRequest req)
    {
        var existingGroups = await _db.Groups.AsNoTracking()
            .Where(g => g.ProgramId == req.ProgramId && g.SemesterId == req.SemesterId)
            .ToListAsync();

        var program = await _db.Programs.AsNoTracking().FirstOrDefaultAsync(p => p.Id == req.ProgramId);
        var pCode = program?.Code ?? "PROG";

        var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.SemesterId);
        var sOrder = (int?)(semester?.Type) ?? 1;

        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
        var lockedGroupIds = await _db.TimetableGroupSnapshots.AsNoTracking()
            .Include(s => s.Timetable)
            .Where(s => s.Timetable != null && resourceHoldingStatuses.Contains(s.Timetable.Status) && s.ProgramId == req.ProgramId && s.SemesterId == req.SemesterId)
            .Select(s => s.StudentGroupId)
            .Distinct()
            .ToListAsync();

        foreach (var yr in req.Years)
        {
            foreach (var sec in yr.Sections)
            {
                var existing = existingGroups.FirstOrDefault(g => g.Year == yr.StudyYear && g.Section == sec.Section);
                sec.IsLocked = existing != null && lockedGroupIds.Contains(existing.Id);

                string secLetter = sec.Section == 1 ? "A" : sec.Section == 2 ? "B" : sec.Section == 3 ? "C" : sec.Section == 4 ? "D" : sec.Section == 5 ? "E" : sec.Section.ToString();
                
                sec.Code = req.AutoGenerateCode ? $"{pCode}-Y{yr.StudyYear}S{sOrder}-{secLetter}" : (existing?.Code ?? "");
                sec.Name = req.AutoGenerateName ? $"{program?.NameEn} Year {yr.StudyYear} Semester {sOrder} Section {secLetter}" : (existing?.Name ?? "");

                if (existing == null)
                {
                    sec.ActionStatus = "Create";
                }
                else
                {
                    if (sec.IsLocked)
                        sec.ActionStatus = "Locked Metadata / Future Count Update";
                    else
                        sec.ActionStatus = "Update";
                }
            }
        }

        return Json(req);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveBulkSetup([FromBody] BulkGroupSetupRequest req)
    {
        if (!ModelState.IsValid) return BadRequest("Invalid Data");

        using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var existingGroups = await _db.Groups
                .Where(g => g.ProgramId == req.ProgramId && g.SemesterId == req.SemesterId)
                .ToListAsync();

            var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
            var lockedGroupIds = await _db.TimetableGroupSnapshots.AsNoTracking()
                .Include(s => s.Timetable)
                .Where(s => s.Timetable != null && resourceHoldingStatuses.Contains(s.Timetable.Status) && s.ProgramId == req.ProgramId && s.SemesterId == req.SemesterId)
                .Select(s => s.StudentGroupId)
                .Distinct()
                .ToListAsync();

            int created = 0, updated = 0;

            foreach (var yr in req.Years)
            {
                foreach (var sec in yr.Sections)
                {
                    if (sec.StudentsCount <= 0) continue; // Skip invalid sizes

                    var existing = existingGroups.FirstOrDefault(g => g.Year == yr.StudyYear && g.Section == sec.Section);
                    bool isLocked = existing != null && lockedGroupIds.Contains(existing.Id);

                    if (existing == null)
                    {
                        if (string.IsNullOrWhiteSpace(sec.Code) || string.IsNullOrWhiteSpace(sec.Name)) return BadRequest($"Missing code/name for Y{yr.StudyYear} S{sec.Section}");
                        
                        var g = new Group {
                            ProgramId = req.ProgramId, SemesterId = req.SemesterId,
                            Year = yr.StudyYear, Section = sec.Section,
                            StudentsCount = sec.StudentsCount, Code = sec.Code, Name = sec.Name,
                            IsActive = req.MarkAllActive
                        };
                        _db.Groups.Add(g);
                        created++;
                    }
                    else
                    {
                        if (isLocked)
                        {
                            // Only update non-academic logic
                            existing.StudentsCount = sec.StudentsCount;
                            if (req.MarkAllActive) existing.IsActive = true;
                        }
                        else
                        {
                            existing.StudentsCount = sec.StudentsCount;
                            if (!string.IsNullOrWhiteSpace(sec.Code)) existing.Code = sec.Code;
                            if (!string.IsNullOrWhiteSpace(sec.Name)) existing.Name = sec.Name;
                            if (req.MarkAllActive) existing.IsActive = true;
                        }
                        updated++;
                    }
                }
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            await _audit.LogUpdateAsync("Student Groups", "BulkSetup", 0, "Bulk Setup", $"Bulk setup applied. Created: {created}, Updated: {updated}", null, null);
            return Json(new { success = true, created, updated });
        }
        catch (Exception)
        {
            await tx.RollbackAsync();
            return StatusCode(500, "An unexpected error occurred while applying bulk setup.");
        }
    }
}






