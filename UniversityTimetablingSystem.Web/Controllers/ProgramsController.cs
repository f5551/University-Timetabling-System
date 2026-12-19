using System.Security.Claims;
using UniversityTimetablingSystem.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class ProgramsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IProgramReportService _reports;
    private readonly IActivityLogService _audit;
    public ProgramsController(AppDbContext db, IProgramReportService reports, IActivityLogService audit) { _db = db; _reports = reports; _audit = audit; }

    public async Task<IActionResult> Index(string? q, string? status, string? active, int? departmentId, bool onlyIssues = false)
    {
        ViewBag.Q = q; ViewBag.SelectedStatus = status; ViewBag.SelectedActive = active;
        ViewBag.SelectedDepartmentId = departmentId; ViewBag.OnlyIssues = onlyIssues;
        ViewBag.Departments = await _db.Departments.AsNoTracking().Where(d => d.IsActive).OrderBy(d => d.NameEn)
            .Select(d => new { d.Id, d.NameEn, d.NameAr, d.Code }).ToListAsync();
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
        var p = await _db.Programs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound();
        return Json(new { id = p.Id, code = p.Code, nameEn = p.NameEn, nameAr = p.NameAr, departmentId = p.DepartmentId, durationYears = p.DurationYears, isActive = p.IsActive });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ProgramFormViewModel m)
    {
        if (!ModelState.IsValid) { TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage))); return RedirectToAction(nameof(Index)); }
        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var dup = await _db.Programs.AnyAsync(p => p.Code == code && (m.Id == null || p.Id != m.Id));
        if (dup) { TempData["Error"] = $"Code '{code}' already exists."; return RedirectToAction(nameof(Index)); }
        if (m.Id == null)
        {
            var newProg = new Domain.Entities.Program { Code = code, NameEn = m.NameEn.Trim(), NameAr = m.NameAr.Trim(), DepartmentId = m.DepartmentId, DurationYears = m.DurationYears, IsActive = m.IsActive };
            _db.Programs.Add(newProg);
            await _db.SaveChangesAsync(); 
            await _audit.LogCreateAsync("Programs", "Program", newProg.Id, newProg.NameEn, $"Created new program {newProg.NameEn}", new { newProg.Code, newProg.NameEn, newProg.NameAr, newProg.IsActive });
            TempData["Success"] = "Program created.";
        }
        else
        {
            var p = await _db.Programs.FindAsync(m.Id.Value); if (p == null) return NotFound();
            var oldValues = new { p.Code, p.NameEn, p.NameAr, p.DepartmentId, p.IsActive };
            p.Code = code; p.NameEn = m.NameEn.Trim(); p.NameAr = m.NameAr.Trim(); p.DepartmentId = m.DepartmentId; p.DurationYears = m.DurationYears; p.IsActive = m.IsActive;
            await _db.SaveChangesAsync(); 
            var newValues = new { p.Code, p.NameEn, p.NameAr, p.DepartmentId, p.IsActive };
            await _audit.LogUpdateAsync("Programs", "Program", p.Id, p.NameEn, $"Updated program {p.NameEn}", oldValues, newValues);
            TempData["Success"] = "Program updated.";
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
        var p = await _db.Programs.FindAsync(id); if (p == null) return NotFound();
        p.IsActive = !p.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Programs", "Program", p.Id, p.NameEn, $"{(p.IsActive ? "Activated" : "Deactivated")} program {p.NameEn}");
        TempData["Success"] = p.IsActive ? "Program activated." : "Program deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Programs.FindAsync(id); if (p == null) return NotFound();
        if (await _db.Groups.AnyAsync(g => g.ProgramId == id) || await _db.CoursePrograms.AnyAsync(c => c.ProgramId == id))
        { TempData["Error"] = "Program has linked courses or groups. Deactivate instead."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { p.Code, p.NameEn, p.NameAr };
        _db.Programs.Remove(p); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Programs", "Program", id, p.NameEn, $"Deleted program {p.NameEn}", oldValues);
        TempData["Success"] = "Program deleted.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var groupsCount = await _db.Groups.CountAsync(g => g.ProgramId == id);
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Programs.Unlink")) return Forbid();

        var coursesCount = await _db.CoursePrograms.Where(cp => cp.ProgramId == id).Select(cp => cp.CourseId).Distinct().CountAsync();
        var courseProgramsCount = await _db.CoursePrograms.CountAsync(cp => cp.ProgramId == id);
        
        if (groupsCount == 0 && coursesCount == 0 && courseProgramsCount == 0) 
            return Content(@"<div class='p-3 text-center text-muted'>No linked data found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This Program is linked to:
                <ul class='mb-0 mt-2'>
                    {(groupsCount > 0 ? $"<li><strong>{groupsCount}</strong> Student Groups</li>" : "")}
                    {(coursesCount > 0 ? $"<li><strong>{coursesCount}</strong> Courses (Primary)</li>" : "")}
                    {(courseProgramsCount > 0 ? $"<li><strong>{courseProgramsCount}</strong> Courses (Cross-listed)</li>" : "")}
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will unassign this program from these groups and courses.</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Programs.Unlink")) return Forbid();

        var groups = await _db.Groups.Where(g => g.ProgramId == id).ToListAsync();
        int groupsCount = groups.Count;
        foreach (var g in groups) g.ProgramId = null;

        int coursesCount = 0;

        var cps = await _db.CoursePrograms.Where(cp => cp.ProgramId == id).ToListAsync();
        int cpsCount = cps.Count;
        _db.CoursePrograms.RemoveRange(cps);

        await _db.SaveChangesAsync();
        
        var p = await _db.Programs.FindAsync(id);
        await _audit.LogUnlinkAsync("Programs", "Program", id, p?.NameEn, $"Unlinked {groupsCount} group(s) and {coursesCount + cpsCount} course(s) from program {p?.NameEn}");
        
        return Json(new { 
            success = true, 
            message = "Program successfully unlinked.",
            details = $"{groupsCount} Group(s) and {coursesCount + cpsCount} Course(s) were unassigned."
        });
    }

    [HttpGet]
    public async Task<IActionResult> ByDepartment(int departmentId)
        => Json(await _db.Programs.AsNoTracking().Where(p => p.DepartmentId == departmentId && p.IsActive)
            .Select(p => new { id = p.Id, nameEn = p.NameEn, nameAr = p.NameAr, durationYears = p.DurationYears }).ToListAsync());
}





