using System.Security.Claims;
using UniversityTimetablingSystem.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class DepartmentsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IDepartmentReportService _reports;
    private readonly IActivityLogService _audit;
    public DepartmentsController(AppDbContext db, IDepartmentReportService reports, IActivityLogService audit) { _db = db; _reports = reports; _audit = audit; }

    public async Task<IActionResult> Index(string? q, string? status, string? active, int? collegeId, bool onlyIssues = false)
    {
        var report = await _reports.GetReportAsync();
        ViewBag.Q = q; ViewBag.SelectedStatus = status; ViewBag.SelectedActive = active;
        ViewBag.SelectedCollegeId = collegeId; ViewBag.OnlyIssues = onlyIssues;
        ViewBag.Colleges = await _db.Colleges.AsNoTracking().OrderBy(c => c.NameEn)
            .Select(c => new { c.Id, c.NameEn, c.NameAr, c.Code, c.IsActive }).ToListAsync();
        ViewBag.HasActiveColleges = await _db.Colleges.AnyAsync(c => c.IsActive);
        return View(report);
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
        var d = await _db.Departments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (d == null) return NotFound();
        return Json(new { id = d.Id, collegeId = d.CollegeId, code = d.Code, nameEn = d.NameEn, nameAr = d.NameAr, isActive = d.IsActive });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(DepartmentFormViewModel m, string? returnQuery)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToIndex(returnQuery);
        }

        var college = await _db.Colleges.FindAsync(m.CollegeId);
        if (college == null) { TempData["Error"] = "Selected college not found."; return RedirectToIndex(returnQuery); }
        if (!college.IsActive) { TempData["Error"] = "Selected college is inactive."; return RedirectToIndex(returnQuery); }

        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var nameEn = (m.NameEn ?? "").Trim();
        var nameAr = (m.NameAr ?? "").Trim();

        var dupCode = await _db.Departments.AnyAsync(d => d.CollegeId == m.CollegeId && d.Code == code && (m.Id == null || d.Id != m.Id));
        if (dupCode) { TempData["Error"] = $"Code '{code}' already exists in the selected college."; return RedirectToIndex(returnQuery); }
        var dupEn = await _db.Departments.AnyAsync(d => d.CollegeId == m.CollegeId && d.NameEn == nameEn && (m.Id == null || d.Id != m.Id));
        if (dupEn) { TempData["Error"] = $"English name '{nameEn}' already exists in the selected college."; return RedirectToIndex(returnQuery); }
        var dupAr = await _db.Departments.AnyAsync(d => d.CollegeId == m.CollegeId && d.NameAr == nameAr && (m.Id == null || d.Id != m.Id));
        if (dupAr) { TempData["Error"] = "Arabic name already exists in the selected college."; return RedirectToIndex(returnQuery); }

        if (m.Id == null)
        {
            var newDept = new Department { Code = code, NameEn = nameEn, NameAr = nameAr, CollegeId = m.CollegeId, IsActive = m.IsActive, CreatedAt = DateTime.UtcNow };
            _db.Departments.Add(newDept);
            await _db.SaveChangesAsync();
            await _audit.LogCreateAsync("Departments", "Department", newDept.Id, newDept.NameEn, $"Created new department {newDept.NameEn}", new { newDept.Code, newDept.NameEn, newDept.NameAr, newDept.IsActive });
            TempData["Success"] = "Department created successfully.";
        }
        else
        {
            var d = await _db.Departments.FindAsync(m.Id.Value);
            if (d == null) return NotFound();
            var oldValues = new { d.Code, d.NameEn, d.NameAr, d.CollegeId, d.IsActive };
            d.Code = code; d.NameEn = nameEn; d.NameAr = nameAr; d.CollegeId = m.CollegeId; d.IsActive = m.IsActive;
            await _db.SaveChangesAsync();
            var newValues = new { d.Code, d.NameEn, d.NameAr, d.CollegeId, d.IsActive };
            await _audit.LogUpdateAsync("Departments", "Department", d.Id, d.NameEn, $"Updated department {d.NameEn}", oldValues, newValues);
            TempData["Success"] = "Department updated successfully.";
        }
        return RedirectToIndex(returnQuery);
    }

    private IActionResult RedirectToIndex(string? returnQuery)
    {
        if (string.IsNullOrWhiteSpace(returnQuery)) return RedirectToAction(nameof(Index));
        return Redirect(Url.Action(nameof(Index)) + (returnQuery.StartsWith("?") ? returnQuery : "?" + returnQuery));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var d = await _db.Departments.FindAsync(id); if (d == null) return NotFound();
        d.IsActive = !d.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Departments", "Department", d.Id, d.NameEn, $"{(d.IsActive ? "Activated" : "Deactivated")} department {d.NameEn}");
        TempData["Success"] = d.IsActive ? "Department activated." : "Department deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var d = await _db.Departments.FindAsync(id); if (d == null) return NotFound();
        var hasPrograms = await _db.Programs.AnyAsync(p => p.DepartmentId == id);
        var hasInstructors = await _db.Instructors.AnyAsync(i => i.DepartmentId == id);
        if (hasPrograms || hasInstructors)
        {
            TempData["Error"] = "This department has related data (programs/courses/instructors/groups). Deactivate it instead.";
            return RedirectToAction(nameof(Index));
        }
        var oldValues = new { d.Code, d.NameEn, d.NameAr };
        _db.Departments.Remove(d); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Departments", "Department", id, d.NameEn, $"Deleted department {d.NameEn}", oldValues);
        TempData["Success"] = "Department deleted.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Departments.Unlink")) return Forbid();

        var progsCount = await _db.Programs.CountAsync(p => p.DepartmentId == id);
        var instCount = await _db.Instructors.CountAsync(i => i.DepartmentId == id);
        
        if (progsCount == 0 && instCount == 0) 
            return Content(@"<div class='p-3 text-center text-muted'>No linked data found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This Department is linked to:
                <ul class='mb-0 mt-2'>
                    {(progsCount > 0 ? $"<li><strong>{progsCount}</strong> Programs</li>" : "")}
                    {(instCount > 0 ? $"<li><strong>{instCount}</strong> Instructors</li>" : "")}
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will remove these items from this department (they will become unassigned).</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Departments.Unlink")) return Forbid();

        var progs = await _db.Programs.Where(p => p.DepartmentId == id).ToListAsync();
        int progCount = progs.Count;
        foreach (var p in progs) p.DepartmentId = null;

        var inst = await _db.Instructors.Where(i => i.DepartmentId == id).ToListAsync();
        int instCount = inst.Count;
        foreach (var i in inst) i.DepartmentId = null;

        await _db.SaveChangesAsync();
        
        var d = await _db.Departments.FindAsync(id);
        await _audit.LogUnlinkAsync("Departments", "Department", id, d?.NameEn, $"Unlinked {progCount} program(s) and {instCount} instructor(s) from department {d?.NameEn}");
        
        return Json(new { 
            success = true, 
            message = "Department successfully unlinked.",
            details = $"{progCount} Program(s) and {instCount} Instructor(s) were unassigned."
        });
    }

    [HttpGet]
    public async Task<IActionResult> ByCollege(int collegeId)
        => Json(await _db.Departments.AsNoTracking().Where(d => d.CollegeId == collegeId && d.IsActive)
            .Select(d => new { id = d.Id, nameEn = d.NameEn, nameAr = d.NameAr }).ToListAsync());
}





