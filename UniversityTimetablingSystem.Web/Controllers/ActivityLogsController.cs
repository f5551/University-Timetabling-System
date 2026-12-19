using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator")]
public class ActivityLogsController : Controller
{
    private readonly AppDbContext _context;
    private readonly UniversityTimetablingSystem.Application.Interfaces.IActivityLogService _logService;

    public ActivityLogsController(AppDbContext context, UniversityTimetablingSystem.Application.Interfaces.IActivityLogService logService)
    {
        _context = context;
        _logService = logService;
    }

    public async Task<IActionResult> Index(ActivityLogFilterViewModel filter, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "ActivityLogs.View")) return Forbid();

        var query = _context.ActivityLogs.AsNoTracking().AsQueryable();

        // Apply filters
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.ToLower();
            query = query.Where(a => 
                (a.Username != null && a.Username.ToLower().Contains(search)) ||
                (a.Action != null && a.Action.ToLower().Contains(search)) ||
                (a.EntityDisplayName != null && a.EntityDisplayName.ToLower().Contains(search)) ||
                (a.Description != null && a.Description.ToLower().Contains(search))
            );
        }

        if (!string.IsNullOrWhiteSpace(filter.Username))
            query = query.Where(a => a.Username == filter.Username);

        if (!string.IsNullOrWhiteSpace(filter.Category))
            query = query.Where(a => a.Category == filter.Category);

        if (!string.IsNullOrWhiteSpace(filter.ActionType))
            query = query.Where(a => a.Action == filter.ActionType);
            
        if (!string.IsNullOrWhiteSpace(filter.EntityName))
            query = query.Where(a => a.EntityName == filter.EntityName);

        if (filter.DateFrom.HasValue)
            query = query.Where(a => a.CreatedAt >= filter.DateFrom.Value);

        if (filter.DateTo.HasValue)
        {
            var endOfDay = filter.DateTo.Value.Date.AddDays(1).AddTicks(-1);
            query = query.Where(a => a.CreatedAt <= endOfDay);
        }

        // Pagination
        filter.PageSize = Math.Clamp(filter.PageSize, 1, 200);
        filter.TotalRecords = await query.CountAsync();
        filter.TotalPages = (int)Math.Ceiling(filter.TotalRecords / (double)filter.PageSize);
        if (filter.PageIndex < 1) filter.PageIndex = 1;
        if (filter.PageIndex > filter.TotalPages && filter.TotalPages > 0) filter.PageIndex = filter.TotalPages;

        var logs = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(a => new ActivityLogViewModel
            {
                Id = a.Id,
                Username = a.Username,
                UserRole = a.UserRole,
                Action = a.Action,
                Category = a.Category,
                EntityName = a.EntityName,
                EntityId = a.EntityId,
                EntityDisplayName = a.EntityDisplayName,
                Description = a.Description,
                IpAddress = a.IpAddress,
                CreatedAt = a.CreatedAt
                // Note: Not loading OldValues and NewValues in list view for performance
            })
            .ToListAsync();

        filter.Logs = logs;

        // Populate dropdowns for filtering
        filter.Categories = await _context.ActivityLogs.Select(a => a.Category).Distinct().OrderBy(c => c).ToListAsync();
        filter.ActionTypes = await _context.ActivityLogs.Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync();
        filter.Entities = await _context.ActivityLogs.Where(a => a.EntityName != null).Select(a => a.EntityName!).Distinct().OrderBy(e => e).ToListAsync();

        return View(filter);
    }

    public async Task<IActionResult> Details(int id, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "ActivityLogs.ViewDetails")) return Forbid();

        var log = await _context.ActivityLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (log == null) return NotFound();

        var vm = new ActivityLogViewModel
        {
            Id = log.Id,
            Username = log.Username,
            UserRole = log.UserRole,
            Action = log.Action,
            Category = log.Category,
            EntityName = log.EntityName,
            EntityId = log.EntityId,
            EntityDisplayName = log.EntityDisplayName,
            Description = log.Description,
            OldValues = log.OldValues,
            NewValues = log.NewValues,
            IpAddress = log.IpAddress,
            UserAgent = log.UserAgent,
            CreatedAt = log.CreatedAt
        };

        return PartialView("_DetailsModal", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CleanOldLogs([FromServices] UniversityTimetablingSystem.Application.Interfaces.IActivityLogService logService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "ActivityLogs.DeleteOldLogs")) return Forbid();

        await logService.DeleteOldLogsAsync(30);
        TempData["Success"] = "Old logs deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}

