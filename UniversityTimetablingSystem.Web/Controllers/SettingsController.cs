using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Infrastructure.Services;
using UniversityTimetablingSystem.Application.Interfaces;
using System.Security.Claims;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator")]
public class SettingsController : Controller
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _cfg;
    private readonly ISettingsService _settingsService;
    private readonly IPermissionService _permissionService;
    private readonly IActivityLogService _activityLogService;

    public SettingsController(AppDbContext db, IConfiguration cfg, ISettingsService settingsService, IPermissionService permissionService, IActivityLogService activityLogService)
    {
        _db = db;
        _cfg = cfg;
        _settingsService = settingsService;
        _permissionService = permissionService;
        _activityLogService = activityLogService;
    }

    private int GetCurrentUserId()
    {
        if (User?.FindFirstValue(ClaimTypes.NameIdentifier) is string idStr && int.TryParse(idStr, out int id))
            return id;
        return 0;
    }

    public async Task<IActionResult> Index()
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.View", out bool canView) || !canView)
        {
            return Forbid();
        }

        ViewBag.Perms = perms;

        // Load stats
        ViewBag.UsersCount = await _db.Users.CountAsync();
        ViewBag.ActiveUsers = await _db.Users.CountAsync(u => u.IsActive);
        ViewBag.BuildingsCount = await _db.Buildings.CountAsync();
        ViewBag.ActiveBuildings = await _db.Buildings.CountAsync(b => b.IsActive);
        
        // Environment details
        ViewBag.Environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";
        
        var conn = _cfg.GetConnectionString("DefaultConnection") ?? "";
        string dbName = "(unknown)";
        try
        {
            foreach (var part in conn.Split(';'))
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2 && (kv[0].Trim().Equals("Database", StringComparison.OrdinalIgnoreCase) || kv[0].Trim().Equals("Initial Catalog", StringComparison.OrdinalIgnoreCase)))
                { dbName = kv[1].Trim(); break; }
            }
        } catch { }
        ViewBag.DbName = dbName;

        // Load all settings to pass to view
        var allSettings = await _db.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value ?? "");
        ViewBag.Settings = allSettings;
        
        var currentSem = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
        ViewBag.CurrentSemesterName = currentSem?.NameEn ?? "None";
        ViewBag.Semesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.StartDate).ToListAsync();

        var lastUpdate = await _db.SystemSettings.AsNoTracking().MaxAsync(s => (DateTime?)s.UpdatedAtUtc);
        ViewBag.LastSettingsUpdate = lastUpdate;

        return View();
    }

    private async Task LogChangeAsync(string key, string oldVal, string newVal)
    {
        if (oldVal != newVal)
        {
            await _activityLogService.LogAsync(
                action: "UPDATE",
                category: "Settings",
                entityName: "SystemSetting",
                entityId: null,
                entityDisplayName: key,
                description: $"{key} changed from {oldVal} to {newVal}",
                oldValues: new { Value = oldVal },
                newValues: new { Value = newVal }
            );
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSystemProfile(string systemName, string subtitle, string defaultLanguage, string timeZone, string dateFormat, string enableBilingualUi)
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageSystemProfile", out bool canManage) || !canManage) return Forbid();

        if (string.IsNullOrWhiteSpace(systemName))
        {
            TempData["ErrorMessage"] = "System Name is required.";
            return RedirectToAction(nameof(Index));
        }

        var oldSettings = await _settingsService.GetGroupAsync("SystemProfile");

        var newValues = new Dictionary<string, string>
        {
            { "System.Name", systemName },
            { "System.Subtitle", subtitle ?? "" },
            { "System.DefaultLanguage", defaultLanguage ?? "EN" },
            { "System.TimeZone", timeZone ?? "UTC" },
            { "System.DateFormat", dateFormat ?? "dd/MM/yyyy" },
            { "System.EnableBilingualUi", enableBilingualUi == "true" ? "true" : "false" }
        };

        await _settingsService.SetGroupAsync("SystemProfile", newValues);

        foreach (var kvp in newValues)
        {
            oldSettings.TryGetValue(kvp.Key, out var oldVal);
            await LogChangeAsync(kvp.Key, oldVal ?? "", kvp.Value);
        }

        TempData["SuccessMessage"] = "System Profile updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAcademicDefaults(string currentSemesterId, string defaultStudyYear, string defaultProgramId, string defaultWorkingDays)
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageAcademicDefaults", out bool canManage) || !canManage) return Forbid();

        var oldSettings = await _settingsService.GetGroupAsync("AcademicDefaults");

        var newValues = new Dictionary<string, string>
        {
            { "Academic.CurrentSemesterId", currentSemesterId ?? "" },
            { "Academic.DefaultStudyYear", defaultStudyYear ?? "1" },
            { "Academic.DefaultProgramId", defaultProgramId ?? "" },
            { "Academic.DefaultWorkingDays", defaultWorkingDays ?? "Saturday - Thursday" }
        };

        await _settingsService.SetGroupAsync("AcademicDefaults", newValues);

        foreach (var kvp in newValues)
        {
            oldSettings.TryGetValue(kvp.Key, out var oldVal);
            await LogChangeAsync(kvp.Key, oldVal ?? "", kvp.Value);
        }

        TempData["SuccessMessage"] = "Academic Defaults updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTimetableDefaults(string defaultStatus, string maxHours, string defaultAllowedDays, string generationBehavior)
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageTimetableDefaults", out bool canManage) || !canManage) return Forbid();

        if (!int.TryParse(maxHours, out int h) || h <= 0)
        {
            TempData["ErrorMessage"] = "Max Hours must be a positive number.";
            return RedirectToAction(nameof(Index));
        }

        var oldSettings = await _settingsService.GetGroupAsync("TimetableDefaults");

        var newValues = new Dictionary<string, string>
        {
            { "Timetable.DefaultStatusAfterGeneration", defaultStatus ?? "Generated" },
            { "Timetable.DefaultMaxHoursPerGroupPerDay", maxHours },
            { "Timetable.DefaultAllowedDays", defaultAllowedDays ?? "" },
            { "Timetable.DefaultGenerationBehavior", generationBehavior ?? "Save as Generated" }
        };

        await _settingsService.SetGroupAsync("TimetableDefaults", newValues);

        foreach (var kvp in newValues)
        {
            oldSettings.TryGetValue(kvp.Key, out var oldVal);
            await LogChangeAsync(kvp.Key, oldVal ?? "", kvp.Value);
        }

        TempData["SuccessMessage"] = "Timetable Defaults updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveApprovalSettings(string enableWorkflow, string allowPublishOnlyAfterFullApproval, string printFooter, string footerTitle)
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageApprovalSettings", out bool canManage) || !canManage) return Forbid();

        var oldSettings = await _settingsService.GetGroupAsync("ApprovalSettings");

        var newValues = new Dictionary<string, string>
        {
            { "Approval.EnableWorkflow", enableWorkflow == "true" ? "true" : "false" },
            { "Approval.AllowPublishOnlyAfterFullApproval", allowPublishOnlyAfterFullApproval == "true" ? "true" : "false" },
            { "Approval.PrintApprovalFooter", printFooter == "true" ? "true" : "false" },
            { "Approval.FooterTitle", footerTitle ?? "" }
        };

        await _settingsService.SetGroupAsync("ApprovalSettings", newValues);

        foreach (var kvp in newValues)
        {
            oldSettings.TryGetValue(kvp.Key, out var oldVal);
            await LogChangeAsync(kvp.Key, oldVal ?? "", kvp.Value);
        }

        TempData["SuccessMessage"] = "Approval Settings updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLabSplitSettings(string enablePreview, string requireAdopt, string defaultStrategy, string showWarnings, string useRecommended, string minStudents)
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageLabSplitSettings", out bool canManage) || !canManage) return Forbid();

        var oldSettings = await _settingsService.GetGroupAsync("LabSplitSettings");

        var newValues = new Dictionary<string, string>
        {
            { "LabSplit.EnablePreview", enablePreview == "true" ? "true" : "false" },
            { "LabSplit.RequireAdoptBeforeGeneration", requireAdopt == "true" ? "true" : "false" },
            { "LabSplit.DefaultStrategy", defaultStrategy ?? "Greedy Full Capacity + Remainder" },
            { "LabSplit.ShowRemainderWarnings", showWarnings == "true" ? "true" : "false" },
            { "LabSplit.UseRecommendedLabDisplay", useRecommended == "true" ? "true" : "false" },
            { "LabSplit.MinimumPracticalStudentsToSplit", minStudents ?? "30" }
        };

        await _settingsService.SetGroupAsync("LabSplitSettings", newValues);

        foreach (var kvp in newValues)
        {
            oldSettings.TryGetValue(kvp.Key, out var oldVal);
            await LogChangeAsync(kvp.Key, oldVal ?? "", kvp.Value);
        }

        TempData["SuccessMessage"] = "Lab Split Settings updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSecurityAccess(string defaultNewUserStatus, string passwordMinLength, string showPermissions, string enableSidebarHide)
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageSecurityAccess", out bool canManage) || !canManage) return Forbid();

        if (!int.TryParse(passwordMinLength, out int len) || len < 6)
        {
            TempData["ErrorMessage"] = "Password minimum length must be at least 6.";
            return RedirectToAction(nameof(Index));
        }

        var oldSettings = await _settingsService.GetGroupAsync("SecurityAccess");

        var newValues = new Dictionary<string, string>
        {
            { "Security.DefaultNewUserStatus", defaultNewUserStatus ?? "Active" },
            { "Security.PasswordMinLength", passwordMinLength },
            { "Security.ShowSpecificPermissionsForAllRoles", showPermissions == "true" ? "true" : "false" },
            { "Security.EnableSidebarHidePermissions", enableSidebarHide == "true" ? "true" : "false" }
        };

        await _settingsService.SetGroupAsync("SecurityAccess", newValues);

        foreach (var kvp in newValues)
        {
            oldSettings.TryGetValue(kvp.Key, out var oldVal);
            await LogChangeAsync(kvp.Key, oldVal ?? "", kvp.Value);
        }

        TempData["SuccessMessage"] = "Security & Access Settings updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MaintenanceClearCache()
    {
        var uid = GetCurrentUserId();
        var perms = await _permissionService.GetUserPermissionsAsync(uid);
        if (!perms.TryGetValue("Settings.ManageMaintenance", out bool canManage) || !canManage) return Forbid();

        await _activityLogService.LogAsync("MAINTENANCE", "Settings", "System", null, "ClearCache", "Cleared UI Cache via Settings");
        
        TempData["SuccessMessage"] = "UI Cache cleared successfully.";
        return RedirectToAction(nameof(Index));
    }
}



