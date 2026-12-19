using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Permission
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Code { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string Category { get; set; } = string.Empty;
    [MaxLength(255)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class RolePermission
{
    public int Id { get; set; }
    public UserRole Role { get; set; }
    
    public int PermissionId { get; set; }
    public Permission? Permission { get; set; }
    
    public bool IsAllowed { get; set; }
}

public class UserPermissionOverride
{
    public int Id { get; set; }
    
    public int UserId { get; set; }
    public User? User { get; set; }
    
    public int PermissionId { get; set; }
    public Permission? Permission { get; set; }
    
    public bool IsAllowed { get; set; }
}
