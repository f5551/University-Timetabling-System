using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Infrastructure.Services;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator")]
public class UsersController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPermissionService _permissionService;
    private readonly IActivityLogService _audit;
    public UsersController(AppDbContext db, IPermissionService permissionService, IActivityLogService audit) 
    { 
        _db = db; 
        _permissionService = permissionService;
        _audit = audit;
    }

    public async Task<IActionResult> Index(string? q, string? role, string? active)
    {
        ViewBag.Q = q; ViewBag.SelectedRole = role; ViewBag.SelectedActive = active;
        var users = await _db.Users.Include(u => u.College).Include(u => u.Department).AsNoTracking().OrderBy(u => u.Username).ToListAsync();
        ViewBag.Colleges = await _db.Colleges.AsNoTracking()
            .OrderBy(c => c.NameEn)
            .Select(c => new { c.Id, c.NameEn, c.Code }).ToListAsync();
        ViewBag.Departments = await _db.Departments.AsNoTracking()
            .OrderBy(d => d.NameEn)
            .Select(d => new { d.Id, d.NameEn, d.Code, d.CollegeId }).ToListAsync();
        ViewBag.PermissionsList = await _permissionService.GetAllPermissionsAsync();
        return View(users);
    }

    [HttpGet]
    public async Task<IActionResult> Get(int id)
    {
        var u = await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return NotFound();
        var perms = await _permissionService.GetUserPermissionsAsync(id);
        return Json(new
        {
            id = u.Id, username = u.Username, fullName = u.FullName, email = u.Email,
            role = (int)u.Role,
            collegeId = u.CollegeId,
            departmentId = u.DepartmentId,
            programId = u.ProgramId,
            isActive = u.IsActive,
            permissions = perms
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetRoleDefaultPermissions(UserRole role)
    {
        var perms = await _permissionService.GetDefaultRolePermissionsAsync(role);
        return Json(perms);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(UserFormViewModel m)
    {
        ModelState.Remove(nameof(UserFormViewModel.Password));
        if (m.Id == null && string.IsNullOrWhiteSpace(m.Password))
            ModelState.AddModelError(nameof(m.Password), "Password is required for new users.");
        if (m.Id == null && (m.Password ?? "").Length < 6)
            ModelState.AddModelError(nameof(m.Password), "Password must be at least 6 characters.");

        // Force ProgramId to null
        m.ProgramId = null;

        // Scope Validation
        switch (m.Role)
        {
            case UserRole.DeanOfFaculty:
                if (m.CollegeId == null) ModelState.AddModelError(nameof(m.CollegeId), "College is required for Dean of Faculty.");
                m.DepartmentId = null;
                break;
            case UserRole.HeadOfDepartment:
            case UserRole.QualityOfficer:
            case UserRole.AcademicCoordinator:
                if (m.CollegeId == null) ModelState.AddModelError(nameof(m.CollegeId), "College is required.");
                if (m.DepartmentId == null) ModelState.AddModelError(nameof(m.DepartmentId), "Department is required.");
                if (m.CollegeId != null && m.DepartmentId != null)
                {
                    var deptValid = await _db.Departments.AnyAsync(d => d.Id == m.DepartmentId && d.CollegeId == m.CollegeId);
                    if (!deptValid) ModelState.AddModelError(nameof(m.DepartmentId), "Department must belong to the selected College.");
                }
                break;
            case UserRole.SystemAdministrator:
            case UserRole.Instructor:
            default:
                m.CollegeId = null;
                m.DepartmentId = null;
                break;
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }

        var username = (m.Username ?? "").Trim();
        var dup = await _db.Users.AnyAsync(u => u.Username == username && (m.Id == null || u.Id != m.Id));
        if (dup) { TempData["Error"] = $"Username '{username}' already exists."; return RedirectToAction(nameof(Index)); }

        int savedUserId;

        if (m.Id == null)
        {
            var (hash, salt) = SeedData.HashPassword(m.Password!);
            var newUser = new User
            {
                Username = username, FullName = m.FullName.Trim(), Email = m.Email,
                Role = m.Role, PasswordHash = hash, Salt = salt, 
                CollegeId = m.CollegeId, DepartmentId = m.DepartmentId, ProgramId = m.ProgramId,
                IsActive = m.IsActive
            };
            _db.Users.Add(newUser);
            await _db.SaveChangesAsync();
            savedUserId = newUser.Id;
            await _audit.LogCreateAsync("Users", "User", newUser.Id, newUser.Username, $"Created new user {newUser.Username}", new { newUser.Username, newUser.Role, newUser.Email, newUser.IsActive });
            TempData["Success"] = "User created.";
        }
        else
        {
            var u = await _db.Users.FindAsync(m.Id.Value); if (u == null) return NotFound();
            var oldValues = new { u.Username, u.Role, u.Email, u.IsActive };
            
            // Prevent changing role or deactivating the last admin
            var admins = await _db.Users.CountAsync(x => x.Role == UserRole.SystemAdministrator && x.IsActive);
            if (u.Role == UserRole.SystemAdministrator && (m.Role != UserRole.SystemAdministrator || !m.IsActive) && admins <= 1)
            { TempData["Error"] = "Cannot modify the role or deactivate the last active System Administrator."; return RedirectToAction(nameof(Index)); }

            u.Username = username; u.FullName = m.FullName.Trim(); u.Email = m.Email;
            u.Role = m.Role; u.IsActive = m.IsActive;
            u.CollegeId = m.CollegeId; u.DepartmentId = m.DepartmentId; u.ProgramId = null;
            await _db.SaveChangesAsync();
            savedUserId = u.Id;
            var newValues = new { u.Username, u.Role, u.Email, u.IsActive };
            await _audit.LogUpdateAsync("Users", "User", u.Id, u.Username, $"Updated user {u.Username}", oldValues, newValues);
            TempData["Success"] = "User updated.";
        }

        if (m.Permissions != null)
        {
            await _permissionService.UpdateUserPermissionsAsync(savedUserId, m.Permissions);
            await _audit.LogPermissionChangeAsync($"Updated permissions for user {username}");
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel m)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors.Select(e => e.ErrorMessage)));
            return RedirectToAction(nameof(Index));
        }
        var u = await _db.Users.FindAsync(m.Id); if (u == null) return NotFound();
        var (hash, salt) = SeedData.HashPassword(m.NewPassword);
        u.PasswordHash = hash; u.Salt = salt;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Users.ResetPassword", "Users", "User", u.Id, u.Username, $"Reset password for user {u.Username}");
        TempData["Success"] = "Password reset.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var u = await _db.Users.FindAsync(id); if (u == null) return NotFound();
        var meIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(meIdStr, out var meId) && meId == id)
        { TempData["Error"] = "You cannot deactivate your own account."; return RedirectToAction(nameof(Index)); }
        var admins = await _db.Users.CountAsync(x => x.Role == UserRole.SystemAdministrator && x.IsActive);
        if (u.Role == UserRole.SystemAdministrator && u.IsActive && admins <= 1)
        { TempData["Error"] = "Cannot deactivate the last active System Administrator."; return RedirectToAction(nameof(Index)); }
        
        u.IsActive = !u.IsActive; await _db.SaveChangesAsync();
        await _audit.LogToggleAsync("Users", "User", u.Id, u.Username, $"{(u.IsActive ? "Activated" : "Deactivated")} user {u.Username}");
        TempData["Success"] = u.IsActive ? "User activated." : "User deactivated.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var u = await _db.Users.FindAsync(id); if (u == null) return NotFound();
        var meIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(meIdStr, out var meId) && meId == id)
        { TempData["Error"] = "You cannot delete your own account."; return RedirectToAction(nameof(Index)); }
        var admins = await _db.Users.CountAsync(x => x.Role == UserRole.SystemAdministrator && x.IsActive);
        if (u.Role == UserRole.SystemAdministrator && u.IsActive && admins <= 1)
        { TempData["Error"] = "Cannot delete the last active Admin."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { u.Username, u.Role, u.Email };
        _db.Users.Remove(u); await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Users", "User", id, u.Username, $"Deleted user {u.Username}", oldValues);
        TempData["Success"] = "User deleted.";
        return RedirectToAction(nameof(Index));
    }


}

