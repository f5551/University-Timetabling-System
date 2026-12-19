using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Infrastructure.Services;
using UniversityTimetablingSystem.Web.Services.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;
using UniversityTimetablingSystem.Web.ViewModels.Rooms;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class RoomsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IRoomReportService _report;
    private readonly IActivityLogService _audit;
    private readonly IRoomAvailabilityService _availabilityService;

    public RoomsController(AppDbContext db, IRoomReportService report, IActivityLogService audit, IRoomAvailabilityService availabilityService) 
    { 
        _db = db; 
        _report = report; 
        _audit = audit; 
        _availabilityService = availabilityService;
    }

    public async Task<IActionResult> Index(string? q, string? active, int? buildingId, int? floor, string? type, string? utilState, int? semesterId, string? utilizationScope, int? selectedTimetableId)
    {
        ViewBag.Q = q; ViewBag.SelectedActive = active;
        ViewBag.SelectedBuildingId = buildingId; ViewBag.SelectedType = type;
        ViewBag.SelectedFloor = floor; ViewBag.SelectedUtilState = utilState;
        var blds = await _db.Buildings.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.NameEn).ToListAsync();
        ViewBag.Buildings = blds;

        var semesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();
        ViewBag.Semesters = semesters;
        
        if (!semesterId.HasValue)
        {
            var currentSem = semesters.FirstOrDefault(s => s.IsCurrent);
            if (currentSem != null) semesterId = currentSem.Id;
        }

        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.IsAllSemesters = semesterId == -1;
        if (semesterId.HasValue && semesterId.Value != -1)
        {
            var sem = semesters.FirstOrDefault(s => s.Id == semesterId.Value);
            ViewBag.SelectedSemesterName = sem != null ? (System.Threading.Thread.CurrentThread.CurrentUICulture.Name.StartsWith("ar") ? sem.NameAr : sem.NameEn) : "";
        }

        var timetables = new List<UniversityTimetablingSystem.Domain.Entities.Timetable>();
        if (semesterId.HasValue && semesterId.Value != -1)
        {
            timetables = await _db.Timetables.AsNoTracking().Where(t => t.SemesterId == semesterId.Value).OrderByDescending(t => t.Id).ToListAsync();
        }
        else
        {
            timetables = await _db.Timetables.AsNoTracking().OrderByDescending(t => t.Id).ToListAsync();
        }
        ViewBag.TimetablesList = timetables;

        if (string.IsNullOrEmpty(utilizationScope))
        {
            utilizationScope = "ResourceHolding";
        }

        ViewBag.UtilizationScope = utilizationScope;
        ViewBag.SelectedTimetableId = selectedTimetableId;

        return View(await _report.GetReportAsync(semesterId, utilizationScope, selectedTimetableId));
    }

    public async Task<IActionResult> Availability(RoomAvailabilityFilterVm filter)
    {
        var blds = await _db.Buildings.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.NameEn).ToListAsync();
        ViewBag.Buildings = new SelectList(blds, "Id", "NameEn");
        
        var tts = await _db.Timetables.AsNoTracking().OrderByDescending(t => t.Id).ToListAsync();
        ViewBag.Timetables = new SelectList(tts, "Id", "Name");

        var grid = await _availabilityService.GetAvailabilityGridAsync(filter);
        return View(grid);
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> DetailsPanel(int id, string utilizationScope = "ResourceHolding", DateTime? date = null, int? semesterId = null, int? selectedTimetableId = null)
    {
        var d = date ?? DateTime.Today;
        var vm = await _availabilityService.GetRoomDetailsPanelAsync(id, utilizationScope, d, semesterId, selectedTimetableId);
        return PartialView("_DetailsPanel", vm);
    }

    [HttpGet]
    public async Task<IActionResult> GetRoomConflicts(int id, int? semesterId = null, string utilizationScope = "ResourceHolding", int? selectedTimetableId = null)
    {
        var conflicts = await _report.GetRoomConflictsAsync(id, semesterId, utilizationScope, selectedTimetableId);
        return PartialView("_ConflictsModal", conflicts);
    }


    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var r = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r == null) return NotFound();
        return Json(new {
            id = r.Id, code = r.Code, name = r.Name, 
            type = (int)(r.Type == UniversityTimetablingSystem.Domain.Enums.RoomType.TutorialRoom ? UniversityTimetablingSystem.Domain.Enums.RoomType.LectureHall : 
                         r.Type == UniversityTimetablingSystem.Domain.Enums.RoomType.ComputerLab ? UniversityTimetablingSystem.Domain.Enums.RoomType.Lab : 
                         r.Type), 
            capacity = r.Capacity,
            buildingId = r.BuildingId ?? 0, floor = r.Floor, roomNumber = r.RoomNumber,
            hasProjector = r.HasProjector, hasComputers = r.HasComputers, hasWhiteboard = r.HasWhiteboard,
            isActive = r.IsActive, notes = r.Notes
        });
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(RoomFormViewModel m)
    {
        if (!ModelState.IsValid) { TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage))); return RedirectToAction(nameof(Index)); }
        
        if (!RoomTypeHelper.IsAllowedForNewInput(m.Type))
        {
            TempData["Error"] = "Invalid Room Type selected. Legacy types are not allowed for new inputs.";
            return RedirectToAction(nameof(Index));
        }

        var code = (m.Code ?? "").Trim().ToUpperInvariant();
        var dup = await _db.Rooms.AnyAsync(r => r.Code == code && (m.Id == null || r.Id != m.Id));
        if (dup) { TempData["Error"] = "Room code already exists."; return RedirectToAction(nameof(Index)); }

        var bldg = await _db.Buildings.AsNoTracking().FirstOrDefaultAsync(b => b.Id == m.BuildingId);
        var bldgName = bldg?.NameEn ?? "";

        if (m.Id == null)
        {
            var newRoom = new Room {
                Code = code, Name = m.Name.Trim(), Type = m.Type, Capacity = m.Capacity,
                BuildingId = m.BuildingId, Building = bldgName, Floor = m.Floor, RoomNumber = m.RoomNumber,
                HasProjector = m.HasProjector, HasComputers = m.HasComputers, HasWhiteboard = m.HasWhiteboard,
                IsActive = m.IsActive, Notes = m.Notes
            };
            _db.Rooms.Add(newRoom);
            await _db.SaveChangesAsync(); 
            await _audit.LogCreateAsync("Rooms", "Room", newRoom.Id, newRoom.Name, $"Created new room {newRoom.Name}", new { newRoom.Code, newRoom.Name, newRoom.Type, newRoom.Capacity, newRoom.IsActive });
            TempData["Success"] = "Room created.";
        }
        else
        {
            var r = await _db.Rooms.FindAsync(m.Id.Value); if (r == null) return NotFound();
            var oldValues = new { r.Code, r.Name, r.Type, r.Capacity, r.BuildingId, r.Floor, r.RoomNumber, r.IsActive };
            r.Code = code; r.Name = m.Name.Trim(); r.Type = m.Type; r.Capacity = m.Capacity;
            r.BuildingId = m.BuildingId; r.Building = bldgName; r.Floor = m.Floor; r.RoomNumber = m.RoomNumber;
            r.HasProjector = m.HasProjector; r.HasComputers = m.HasComputers; r.HasWhiteboard = m.HasWhiteboard;
            r.IsActive = m.IsActive; r.Notes = m.Notes;
            await _db.SaveChangesAsync(); 
            var newValues = new { r.Code, r.Name, r.Type, r.Capacity, r.BuildingId, r.Floor, r.RoomNumber, r.IsActive };
            await _audit.LogUpdateAsync("Rooms", "Room", r.Id, r.Name, $"Updated room {r.Name}", oldValues, newValues);
            TempData["Success"] = "Room updated.";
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
        var r = await _db.Rooms.FindAsync(id); if (r == null) return NotFound();
        r.IsActive = !r.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Rooms", "Room", r.Id, r.Name, $"{(r.IsActive ? "Activated" : "Deactivated")} room {r.Name}");
        TempData["Success"] = r.IsActive ? "Room activated." : "Room deactivated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var r = await _db.Rooms.FindAsync(id); if (r == null) return NotFound();
        if (await _db.ScheduleEntries.AnyAsync(e => e.RoomId == id))
        { TempData["Error"] = "Room is used in schedule entries. Deactivate instead."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { r.Code, r.Name };
        _db.Rooms.Remove(r); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Rooms", "Room", id, r.Name, $"Deleted room {r.Name}", oldValues);
        TempData["Success"] = "Room deleted.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> UnlinkInfo(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Rooms.Unlink")) return Forbid();

        var schedCount = await _db.ScheduleEntries.CountAsync(e => e.RoomId == id);
        
        if (schedCount == 0) 
            return Content(@"<div class='p-3 text-center text-muted'>No linked data found. Safe to delete.</div>");
        
        var html = $@"
            <div class='alert alert-warning' data-has-links='true'>
                <i class='bi bi-exclamation-triangle'></i> This Room is linked to:
                <ul class='mb-0 mt-2'>
                    <li><strong>{schedCount}</strong> Schedule Entries</li>
                </ul>
            </div>
            <p class='small text-muted'>Unlinking will permanently delete these scheduled entries.</p>
        ";
        return Content(html, "text/html");
    }

    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmUnlink(int id, [FromServices] IPermissionService permSvc)
    {
        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        if (!await permSvc.HasPermissionAsync(uid, "Rooms.Unlink")) return Forbid();

        var entries = await _db.ScheduleEntries.Where(e => e.RoomId == id).ToListAsync();
        int entriesCount = entries.Count;
        _db.ScheduleEntries.RemoveRange(entries);

        await _db.SaveChangesAsync();
        
        var r = await _db.Rooms.FindAsync(id);
        await _audit.LogUnlinkAsync("Rooms", "Room", id, r?.Name, $"Unlinked {entriesCount} schedule entries from room {r?.Name}");
        
        return Json(new { 
            success = true, 
            message = "Room successfully unlinked.",
            details = $"{entriesCount} Schedule Entry/Entries were removed."
        });
    }
}





