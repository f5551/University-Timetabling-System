using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class TimeSlotsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IActivityLogService _audit;
    public TimeSlotsController(AppDbContext db, IActivityLogService audit) { _db = db; _audit = audit; }

    public async Task<IActionResult> Index(string? active)
    {
        ViewBag.SelectedActive = active;
        var q = _db.TimeSlots.AsQueryable();
        if (active == "true") q = q.Where(t => t.IsActive);
        if (active == "false") q = q.Where(t => !t.IsActive);
        return View(await q.OrderBy(t => t.OrderIndex).AsNoTracking().ToListAsync());
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var t = await _db.TimeSlots.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        return Json(new
        {
            id = t.Id, name = t.Name, orderIndex = t.OrderIndex,
            startTime = t.StartTime.ToString(@"hh\:mm"),
            endTime = t.EndTime.ToString(@"hh\:mm"),
            isActive = t.IsActive
        });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(TimeSlotFormViewModel m)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }
        if (m.EndTime <= m.StartTime)
        { TempData["Error"] = "End Time must be after Start Time."; return RedirectToAction(nameof(Index)); }

        var dupOrder = await _db.TimeSlots.AnyAsync(t => t.OrderIndex == m.OrderIndex && (m.Id == null || t.Id != m.Id));
        if (dupOrder) { TempData["Error"] = $"Order {m.OrderIndex} is already used."; return RedirectToAction(nameof(Index)); }

        var overlap = await _db.TimeSlots.AnyAsync(t =>
            (m.Id == null || t.Id != m.Id) &&
            m.StartTime < t.EndTime && t.StartTime < m.EndTime);
        if (overlap) { TempData["Error"] = "This time range overlaps with another time slot."; return RedirectToAction(nameof(Index)); }

        if (m.Id == null)
        {
            var newSlot = new TimeSlot
            {
                Name = m.Name.Trim(), OrderIndex = m.OrderIndex,
                StartTime = m.StartTime, EndTime = m.EndTime, IsActive = m.IsActive
            };
            _db.TimeSlots.Add(newSlot);
            await _db.SaveChangesAsync();
            await _audit.LogCreateAsync("TimeSlots", "TimeSlot", newSlot.Id, newSlot.Name, $"Created new time slot {newSlot.Name}", new { newSlot.Name, newSlot.OrderIndex, newSlot.StartTime, newSlot.EndTime, newSlot.IsActive });
            TempData["Success"] = "Time slot created.";
        }
        else
        {
            var t = await _db.TimeSlots.FindAsync(m.Id.Value); if (t == null) return NotFound();
            var oldValues = new { t.Name, t.OrderIndex, t.StartTime, t.EndTime, t.IsActive };
            t.Name = m.Name.Trim(); t.OrderIndex = m.OrderIndex;
            t.StartTime = m.StartTime; t.EndTime = m.EndTime; t.IsActive = m.IsActive;
            await _db.SaveChangesAsync();
            var newValues = new { t.Name, t.OrderIndex, t.StartTime, t.EndTime, t.IsActive };
            await _audit.LogUpdateAsync("TimeSlots", "TimeSlot", t.Id, t.Name, $"Updated time slot {t.Name}", oldValues, newValues);
            TempData["Success"] = "Time slot updated.";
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
        var t = await _db.TimeSlots.FindAsync(id); if (t == null) return NotFound();
        t.IsActive = !t.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("TimeSlots", "TimeSlot", t.Id, t.Name, $"{(t.IsActive ? "Activated" : "Deactivated")} time slot {t.Name}");
        TempData["Success"] = t.IsActive ? "Time slot activated." : "Time slot deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await _db.TimeSlots.FindAsync(id); if (t == null) return NotFound();
        var inUse = await _db.ScheduleEntries.AnyAsync(e => e.TimeSlotId == id)
            || await _db.InstructorAvailability.AnyAsync(a => a.TimeSlotId == id);
        if (inUse) { TempData["Error"] = "Time slot is in use. Deactivate it instead."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { t.Name, t.OrderIndex, t.StartTime, t.EndTime };
        _db.TimeSlots.Remove(t); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("TimeSlots", "TimeSlot", id, t.Name, $"Deleted time slot {t.Name}", oldValues);
        TempData["Success"] = "Time slot deleted.";
        return RedirectToAction(nameof(Index));
    }
}





