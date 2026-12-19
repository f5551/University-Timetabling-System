using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class PermissionService : IPermissionService
{
    private readonly AppDbContext _context;

    public PermissionService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<Permission>> GetAllPermissionsAsync()
    {
        return await _context.Permissions
            .Where(p => p.IsActive)
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Id)
            .ToListAsync();
    }

    public async Task<Dictionary<string, bool>> GetDefaultRolePermissionsAsync(UserRole role)
    {
        var rolePerms = await _context.RolePermissions
            .Include(rp => rp.Permission)
            .Where(rp => rp.Role == role && rp.Permission!.IsActive)
            .ToListAsync();

        return rolePerms.ToDictionary(rp => rp.Permission!.Code, rp => rp.IsAllowed);
    }

    public async Task<Dictionary<string, bool>> GetUserPermissionsAsync(int userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null || !user.IsActive) return new Dictionary<string, bool>();

        // 1. Get Role Defaults
        var roleDefaults = await GetDefaultRolePermissionsAsync(user.Role);

        // 2. Get User Overrides
        var overrides = await _context.UserPermissionOverrides
            .Include(upo => upo.Permission)
            .Where(upo => upo.UserId == userId && upo.Permission!.IsActive)
            .ToListAsync();

        // 3. Merge
        foreach (var over in overrides)
        {
            roleDefaults[over.Permission!.Code] = over.IsAllowed;
        }

        return roleDefaults;
    }

    public async Task<bool> HasPermissionAsync(int userId, string permissionCode)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null || !user.IsActive) return false;

        var permission = await _context.Permissions.FirstOrDefaultAsync(p => p.Code == permissionCode && p.IsActive);
        if (permission == null) return false;

        // Check Override
        var over = await _context.UserPermissionOverrides
            .FirstOrDefaultAsync(upo => upo.UserId == userId && upo.PermissionId == permission.Id);
            
        if (over != null)
        {
            return over.IsAllowed;
        }

        // Check Role Default
        var rolePerm = await _context.RolePermissions
            .FirstOrDefaultAsync(rp => rp.Role == user.Role && rp.PermissionId == permission.Id);

        return rolePerm?.IsAllowed ?? false;
    }

    public async Task UpdateUserPermissionsAsync(int userId, Dictionary<string, bool> permissions)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null) return;

        var roleDefaults = await GetDefaultRolePermissionsAsync(user.Role);
        var existingOverrides = await _context.UserPermissionOverrides
            .Where(upo => upo.UserId == userId)
            .ToListAsync();

        var allPerms = await _context.Permissions.ToListAsync();

        foreach (var kvp in permissions)
        {
            var code = kvp.Key;
            var isAllowed = kvp.Value;
            var permId = allPerms.FirstOrDefault(p => p.Code == code)?.Id;

            if (permId == null) continue;

            bool isDefault = roleDefaults.ContainsKey(code) ? roleDefaults[code] : false;
            var existingOverride = existingOverrides.FirstOrDefault(o => o.PermissionId == permId);

            if (isAllowed == isDefault)
            {
                // Matches default, remove override if exists
                if (existingOverride != null)
                {
                    _context.UserPermissionOverrides.Remove(existingOverride);
                }
            }
            else
            {
                // Different from default, add or update override
                if (existingOverride != null)
                {
                    existingOverride.IsAllowed = isAllowed;
                }
                else
                {
                    _context.UserPermissionOverrides.Add(new UserPermissionOverride
                    {
                        UserId = userId,
                        PermissionId = permId.Value,
                        IsAllowed = isAllowed
                    });
                }
            }
        }

        await _context.SaveChangesAsync();
    }
}
