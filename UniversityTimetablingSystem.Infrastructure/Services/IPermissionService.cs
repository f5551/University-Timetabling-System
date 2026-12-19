using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(int userId, string permissionCode);
    Task<List<Permission>> GetAllPermissionsAsync();
    Task<Dictionary<string, bool>> GetDefaultRolePermissionsAsync(UserRole role);
    Task<Dictionary<string, bool>> GetUserPermissionsAsync(int userId);
    Task UpdateUserPermissionsAsync(int userId, Dictionary<string, bool> permissions);
}
