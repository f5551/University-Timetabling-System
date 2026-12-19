using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.Services;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Claims;
using UniversityTimetablingSystem.Infrastructure.Services;
using UniversityTimetablingSystem.Application.Interfaces;
using System;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class GlobalConflictsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IScheduleConflictService _conflictService;
    private readonly IPermissionService _permissionService;
    private readonly ITimetableApprovalService _approvalService;

    public GlobalConflictsController(AppDbContext db, IScheduleConflictService conflictService, IPermissionService permissionService, ITimetableApprovalService approvalService)
    {
        _db = db;
        _conflictService = conflictService;
        _permissionService = permissionService;
        _approvalService = approvalService;
    }

    private async Task<bool> CanManageGlobalConflictsAsync()
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid)) return false;

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid);
        if (user == null || !user.IsActive) return false;

        if (await _permissionService.HasPermissionAsync(uid, "Timetables.ManageGlobalConflicts"))
            return true;

        return user.Role == UserRole.SystemAdministrator || user.Role == UserRole.QualityOfficer;
    }

    public async Task<IActionResult> Index()
    {
        if (!await CanManageGlobalConflictsAsync())
        {
            return Forbid();
        }

        // Fetch all cross-timetable conflicts
        var globalConflicts = await _db.ScheduleConflicts
            .Include(c => c.Timetable)
            .Include(c => c.FirstScheduleEntry)
                .ThenInclude(e => e!.Course)
            .Include(c => c.FirstScheduleEntry)
                .ThenInclude(e => e!.Room)
            .Include(c => c.FirstScheduleEntry)
                .ThenInclude(e => e!.Instructor)
            .Include(c => c.FirstScheduleEntry)
                .ThenInclude(e => e!.Group)
            .Include(c => c.SecondScheduleEntry)
                .ThenInclude(e => e!.Timetable)
            .Where(c => c.ConflictType.StartsWith("CrossTimetable"))
            .OrderByDescending(c => c.TimetableId)
            .ToListAsync();

        var brokenDrafts = await _db.Timetables
            .Include(t => t.Entries)
            .Where(t => t.Status == TimetableStatus.Draft && t.Entries.Any())
            .ToListAsync();

        ViewBag.BrokenDraftsCount = brokenDrafts.Count;

        return View(globalConflicts);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RecalculateAll()
    {
        if (!await CanManageGlobalConflictsAsync()) return Forbid();

        var resourceHolding = await _db.Timetables
            .Where(t => TimetableStatusHelper.ResourceHoldingStatuses.Contains(t.Status))
            .Select(t => t.Id)
            .ToListAsync();

        int conflictsFound = 0;
        foreach (var id in resourceHolding)
        {
            var summary = await _conflictService.RecalculateTimetableConflictsAsync(id);
            conflictsFound += summary.TotalConflicts;
        }

        TempData["Success"] = $"Recalculation complete. Found {conflictsFound} total conflicts across all active timetables.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RepairDrafts()
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid)) return Forbid();

        var user = await _db.Users.FindAsync(uid);
        if (user == null || !user.IsActive || user.Role != UserRole.SystemAdministrator) return Forbid();

        // Find Draft timetables that have schedule entries (i.e., hit the Generation Status Bug)
        var brokenDrafts = await _db.Timetables
            .Include(t => t.Entries)
            .Where(t => t.Status == TimetableStatus.Draft && t.Entries.Any())
            .ToListAsync();

        int count = 0;
        foreach (var t in brokenDrafts)
        {
            t.Status = TimetableStatus.Generated;
            _db.Timetables.Update(t);
            count++;
        }

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Repaired {count} timetables from Draft to Generated. Please run Recalculate All to discover newly surfacing conflicts.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNeedsRevision(int id)
    {
        if (!await CanManageGlobalConflictsAsync()) return Forbid();

        var t = await _db.Timetables.FindAsync(id);
        if (t == null) return NotFound();

        if (t.Status == TimetableStatus.Archived)
        {
            TempData["Error"] = "Archived timetables cannot be marked as Needs Revision.";
            return RedirectToAction(nameof(Index));
        }

        t.Status = TimetableStatus.NeedsRevision;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Timetable '{t.Name}' marked as Needs Revision.";
        return RedirectToAction(nameof(Index));
    }
}
