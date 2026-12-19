using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class User
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Username { get; set; } = string.Empty;
    [Required, MaxLength(255)] public string PasswordHash { get; set; } = string.Empty;
    [MaxLength(64)] public string Salt { get; set; } = string.Empty;
    [MaxLength(150)] public string? FullName { get; set; }
    [MaxLength(150)] public string? Email { get; set; }
    public UserRole Role { get; set; } = UserRole.SystemAdministrator;

    public int? CollegeId { get; set; }
    public College? College { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public int? ProgramId { get; set; }
    public Program? Program { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
