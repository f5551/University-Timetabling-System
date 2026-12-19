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
public class CollegesController : Controller
{
    private readonly AppDbContext _db;
    private readonly ICollegeReportService _reports;
    private readonly IActivityLogService _audit;
    public CollegesController(AppDbContext db, ICollegeReportService reports, IActivityLogService audit) { _db = db; _reports = reports; _audit = audit; }

    public async Task<IActionResult> Index(string? q, string? status, string? active, bool onlyIssues = false)
    {
        var report = await _reports.GetReportAsync();
        ViewBag.Q = q; ViewBag.SelectedStatus = status; ViewBag.SelectedActive = active; ViewBag.OnlyIssues = onlyIssues;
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

    // Returns college fields as JSON for prefilling the Edit modal
    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var c = await _db.Colleges.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        return Json(new { id = c.Id, code = c.Code, nameEn = c.NameEn, nameAr = c.NameAr, description = c.Description, isActive = c.IsActive });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CollegeFormViewModel m)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }

        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var nameEn = (m.NameEn ?? "").Trim();
        var nameAr = (m.NameAr ?? "").Trim();

        var dupCode = await _db.Colleges.AnyAsync(c => c.Code == code && (m.Id == null || c.Id != m.Id));
        if (dupCode) { TempData["Error"] = $"Code '{code}' already exists."; return RedirectToAction(nameof(Index)); }
        var dupEn = await _db.Colleges.AnyAsync(c => c.NameEn == nameEn && (m.Id == null || c.Id != m.Id));
        if (dupEn) { TempData["Error"] = $"English name '{nameEn}' already exists."; return RedirectToAction(nameof(Index)); }
        var dupAr = await _db.Colleges.AnyAsync(c => c.NameAr == nameAr && (m.Id == null || c.Id != m.Id));
        if (dupAr) { TempData["Error"] = $"Arabic name already exists."; return RedirectToAction(nameof(Index)); }

        if (m.Id == null)
        {
            var newCollege = new College { Code = code, NameEn = nameEn, NameAr = nameAr, Description = m.Description, IsActive = m.IsActive, CreatedAt = DateTime.UtcNow };
            _db.Colleges.Add(newCollege);
            await _db.SaveChangesAsync();
            await _audit.LogCreateAsync("Colleges", "College", newCollege.Id, newCollege.NameEn, $"Created new college {newCollege.NameEn}", new { newCollege.Code, newCollege.NameEn, newCollege.NameAr, newCollege.IsActive });
            TempData["Success"] = "College created successfully.";
        }
        else
        {
            var c = await _db.Colleges.FindAsync(m.Id.Value);
            if (c == null) return NotFound();
            var oldValues = new { c.Code, c.NameEn, c.NameAr, c.IsActive };
            c.Code = code; c.NameEn = nameEn; c.NameAr = nameAr; c.Description = m.Description; c.IsActive = m.IsActive;
            await _db.SaveChangesAsync();
            var newValues = new { c.Code, c.NameEn, c.NameAr, c.IsActive };
            await _audit.LogUpdateAsync("Colleges", "College", c.Id, c.NameEn, $"Updated college {c.NameEn}", oldValues, newValues);
            TempData["Success"] = "College updated successfully.";
        }
        return RedirectToAction(nameof(Index));
    }

    // Legacy endpoints kept for backward compatibility (redirect to Index)
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var c = await _db.Colleges.FindAsync(id); if (c == null) return NotFound();
        c.IsActive = !c.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Colleges", "College", c.Id, c.NameEn, $"{(c.IsActive ? "Activated" : "Deactivated")} college {c.NameEn}");
        TempData["Success"] = c.IsActive ? "College activated." : "College deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Colleges.FindAsync(id); if (c == null) return NotFound();
        if (await _db.Departments.AnyAsync(d => d.CollegeId == id))
        { TempData["Error"] = "Cannot delete: this college has linked departments."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { c.Code, c.NameEn, c.NameAr };
        _db.Colleges.Remove(c); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Colleges", "College", id, c.NameEn, $"Deleted college {c.NameEn}", oldValues);
        TempData["Success"] = "College deleted.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Colleges.Unlink")) return Forbid();

        var deptsCount = await _db.Departments.CountAsync(d => d.CollegeId == id);
        if (deptsCount == 0) return Content(@"<div class='p-3 text-center text-muted'>No linked data found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This College is linked to:
                <ul class='mb-0 mt-2'>
                    <li><strong>{deptsCount}</strong> Departments</li>
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will remove these departments from this college (they will become unassigned).</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Colleges.Unlink")) return Forbid();

        var depts = await _db.Departments.Where(d => d.CollegeId == id).ToListAsync();
        int count = depts.Count;
        foreach (var d in depts) d.CollegeId = null;
        await _db.SaveChangesAsync();
        
        var c = await _db.Colleges.FindAsync(id);
        await _audit.LogUnlinkAsync("Colleges", "College", id, c?.NameEn, $"Unlinked {count} department(s) from college {c?.NameEn}");
        
        return Json(new { 
            success = true, 
            message = "College successfully unlinked.",
            details = $"{count} Department(s) were unassigned."
        });
    }
}





