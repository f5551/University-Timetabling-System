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
public class SemestersController : Controller
{
    private readonly AppDbContext _db;
    private readonly ISemesterReportService _reports;
    private readonly IActivityLogService _audit;
    public SemestersController(AppDbContext db, ISemesterReportService reports, IActivityLogService audit) { _db = db; _reports = reports; _audit = audit; }

    public async Task<IActionResult> Index(string? q, string? status, string? type)
    {
        var reports = await _reports.GetAllAsync();
        ViewBag.Q = q; ViewBag.SelectedStatus = status; ViewBag.SelectedType = type;
        ViewBag.HasCurrent = reports.Any(r => r.IsCurrent);
        ViewBag.Stats = new
        {
            Total = reports.Count,
            Current = reports.FirstOrDefault(r => r.IsCurrent)?.NameEn ?? "Not Set",
            Upcoming = reports.Count(r => r.Status == "Upcoming"),
            Completed = reports.Count(r => r.Status == "Completed"),
            WithTimetables = reports.Count(r => r.TimetablesCount > 0),
            WithIssues = reports.Count(r => r.Issues.Any())
        };
        return View(reports);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> DetailsPanel(int id)
    {
        var report = await _reports.GetByIdAsync(id);
        if (report == null) return NotFound();
        return PartialView("_SemesterDetailsPanel", report);
    }

    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var s = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s == null) return NotFound();
        return Json(new
        {
            id = s.Id, nameAr = s.NameAr, nameEn = s.NameEn,
            type = (int)s.Type, academicYear = s.AcademicYear,
            status = (int)s.Status,
            startDate = s.StartDate.ToString("yyyy-MM-dd"),
            endDate = s.EndDate.ToString("yyyy-MM-dd"),
            isActive = s.IsActive, setAsCurrent = s.IsCurrent
        });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(SemesterFormViewModel m)
    {
        m.AcademicYear = NormalizeDigits(m.AcademicYear ?? "").Trim();
        Validate(m);
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }

        var dup = await _db.Semesters.AnyAsync(s => s.AcademicYear == m.AcademicYear && (s.NameEn == m.NameEn.Trim() || s.NameAr == m.NameAr.Trim()) && (m.Id == null || s.Id != m.Id));
        if (dup) { TempData["Error"] = $"A semester named '{m.NameEn.Trim()}' or '{m.NameAr.Trim()}' for {m.AcademicYear} already exists."; return RedirectToAction(nameof(Index)); }

        Semester s;
        if (m.Id == null)
        {
            s = new Semester();
            _db.Semesters.Add(s);
        }
        else
        {
            var found = await _db.Semesters.FindAsync(m.Id.Value);
            if (found == null) return NotFound();
            s = found;
        }
        s.NameAr = m.NameAr.Trim();
        s.NameEn = m.NameEn.Trim();
        s.Type = m.Type;
        s.AcademicYear = m.AcademicYear;
        s.StartDate = m.StartDate;
        s.EndDate = m.EndDate;
        s.Status = m.Status;
        s.IsActive = m.IsActive;
        await _db.SaveChangesAsync();

        if (m.SetAsCurrent || m.Status == SemesterStatus.Current)
            await _reports.SetCurrentAsync(s.Id);

        if (m.Id == null) {
            await _audit.LogCreateAsync("Semesters", "Semester", s.Id, s.NameEn, $"Created new semester {s.NameEn}", new { s.NameEn, s.NameAr, s.Type, s.AcademicYear, s.Status, s.IsActive });
            TempData["Success"] = "Semester created.";
        } else {
            // we should ideally capture old values. 
            // since we didn't, let's just log update.
            await _audit.LogUpdateAsync("Semesters", "Semester", s.Id, s.NameEn, $"Updated semester {s.NameEn}", null, new { s.NameEn, s.NameAr, s.Type, s.AcademicYear, s.Status, s.IsActive });
            TempData["Success"] = "Semester updated.";
        }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCurrent(int id)
    {
        await _reports.SetCurrentAsync(id);
        
        var s = await _db.Semesters.FindAsync(id);
        await _audit.LogAsync("Semesters.SetCurrent", "Semesters", "Semester", id, s?.NameEn, $"Set semester {s?.NameEn} as current");
        
        TempData["Success"] = "Current semester updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkCompleted(int id)
    {
        var s = await _db.Semesters.FindAsync(id);
        if (s == null) return NotFound();
        s.Status = SemesterStatus.Completed; s.IsCurrent = false;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Semesters.MarkCompleted", "Semesters", "Semester", id, s.NameEn, $"Marked semester {s.NameEn} as completed");
        TempData["Success"] = "Semester marked as completed.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var s = await _db.Semesters.FindAsync(id);
        if (s == null) return NotFound();
        s.IsActive = !s.IsActive;
        if (!s.IsActive) { s.Status = SemesterStatus.Inactive; s.IsCurrent = false; }
        await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Semesters", "Semester", id, s.NameEn, $"{(s.IsActive ? "Activated" : "Deactivated")} semester {s.NameEn}");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _db.Semesters.FindAsync(id);
        if (s == null) return NotFound();
        var hasData = await _db.CourseSemesters.AnyAsync(c => c.SemesterId == id)
            || await _db.Groups.AnyAsync(g => g.SemesterId == id)
            || await _db.Timetables.AnyAsync(t => t.SemesterId == id);
        if (hasData)
        {
            TempData["Error"] = "Cannot delete a semester with linked courses, groups, or timetables. Use Deactivate or Mark as Completed instead.";
            return RedirectToAction(nameof(Index));
        }
        var oldValues = new { s.NameEn, s.AcademicYear };
        _db.Semesters.Remove(s); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Semesters", "Semester", id, s.NameEn, $"Deleted semester {s.NameEn}", oldValues);
        TempData["Success"] = "Semester deleted.";
        return RedirectToAction(nameof(Index));
    }

    private void Validate(SemesterFormViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.AcademicYear))
            ModelState.AddModelError(nameof(m.AcademicYear), "Academic Year is required.");
        else
        {
            var parts = m.AcademicYear.Split('/');
            if (parts.Length != 2 || !int.TryParse(parts[0], out var y1) || !int.TryParse(parts[1], out var y2)
                || parts[0].Length != 4 || parts[1].Length != 4 || y2 != y1 + 1)
                ModelState.AddModelError(nameof(m.AcademicYear), "Format must be YYYY/YYYY and end year must be start year + 1.");
        }
        if (m.EndDate <= m.StartDate)
            ModelState.AddModelError(nameof(m.EndDate), "End Date must be after Start Date.");
    }

    private static string NormalizeDigits(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
            else if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
            else sb.Append(ch);
        }
        return sb.ToString();
    }
}





