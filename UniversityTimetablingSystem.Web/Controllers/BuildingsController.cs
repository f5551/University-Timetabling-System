using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class BuildingsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IActivityLogService _audit;
    public BuildingsController(AppDbContext db, IActivityLogService audit) { _db = db; _audit = audit; }

    public async Task<IActionResult> Index(string? q, string? active)
    {
        ViewBag.Q = q; ViewBag.SelectedActive = active;
        var buildings = await _db.Buildings.AsNoTracking().OrderBy(b => b.NameEn).ToListAsync();
        var counts = await _db.Rooms.AsNoTracking()
            .Where(r => r.BuildingId != null)
            .GroupBy(r => r.BuildingId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count);
        ViewBag.RoomsCount = counts;
        return View(buildings);
    }

    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var b = await _db.Buildings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (b == null) return NotFound();
        return Json(new
        {
            id = b.Id, code = b.Code, nameEn = b.NameEn, nameAr = b.NameAr,
            floorsCount = b.FloorsCount, location = b.Location,
            description = b.Description, isActive = b.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    public async Task<IActionResult> Save(BuildingFormViewModel m)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }
        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var dup = await _db.Buildings.AnyAsync(b => b.Code == code && (m.Id == null || b.Id != m.Id));
        if (dup) { TempData["Error"] = $"Code '{code}' already exists."; return RedirectToAction(nameof(Index)); }

        if (m.Id == null)
        {
            var newBuilding = new Building
            {
                Code = code, NameEn = m.NameEn.Trim(), NameAr = m.NameAr.Trim(),
                FloorsCount = m.FloorsCount, Location = m.Location, Description = m.Description,
                IsActive = m.IsActive
            };
            _db.Buildings.Add(newBuilding);
            await _db.SaveChangesAsync();
            await _audit.LogCreateAsync("Buildings", "Building", newBuilding.Id, newBuilding.NameEn, $"Created new building {newBuilding.NameEn}", new { newBuilding.Code, newBuilding.NameEn, newBuilding.IsActive });
            TempData["Success"] = "Building created.";
        }
        else
        {
            var b = await _db.Buildings.FindAsync(m.Id.Value); if (b == null) return NotFound();
            var oldValues = new { b.Code, b.NameEn, b.NameAr, b.FloorsCount, b.IsActive };
            b.Code = code; b.NameEn = m.NameEn.Trim(); b.NameAr = m.NameAr.Trim();
            b.FloorsCount = m.FloorsCount; b.Location = m.Location; b.Description = m.Description;
            b.IsActive = m.IsActive;
            await _db.SaveChangesAsync();
            var newValues = new { b.Code, b.NameEn, b.NameAr, b.FloorsCount, b.IsActive };
            await _audit.LogUpdateAsync("Buildings", "Building", b.Id, b.NameEn, $"Updated building {b.NameEn}", oldValues, newValues);
            TempData["Success"] = "Building updated.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Roles = "SystemAdministrator,AcademicCoordinator")] public IActionResult Create() => RedirectToAction(nameof(Index));
    [HttpGet, Authorize(Roles = "SystemAdministrator,AcademicCoordinator")] public IActionResult Edit(int id) => RedirectToAction(nameof(Index));

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var b = await _db.Buildings.FindAsync(id); if (b == null) return NotFound();
        b.IsActive = !b.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Buildings", "Building", b.Id, b.NameEn, $"{(b.IsActive ? "Activated" : "Deactivated")} building {b.NameEn}");
        TempData["Success"] = b.IsActive ? "Building activated." : "Building deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    public async Task<IActionResult> Delete(int id)
    {
        var b = await _db.Buildings.FindAsync(id); if (b == null) return NotFound();
        if (await _db.Rooms.AnyAsync(r => r.BuildingId == id))
        { TempData["Error"] = "Building has rooms - deactivate instead."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { b.Code, b.NameEn };
        _db.Buildings.Remove(b); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Buildings", "Building", id, b.NameEn, $"Deleted building {b.NameEn}", oldValues);
        TempData["Success"] = "Building deleted.";
        return RedirectToAction(nameof(Index));
    }
}
