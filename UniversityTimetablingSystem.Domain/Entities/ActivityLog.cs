using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class ActivityLog
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    [MaxLength(150)] public string? Username { get; set; }
    [MaxLength(100)] public string? UserRole { get; set; }

    [Required, MaxLength(100)] public string Action { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string Category { get; set; } = string.Empty;
    
    [MaxLength(150)] public string? EntityName { get; set; }
    public int? EntityId { get; set; }
    [MaxLength(250)] public string? EntityDisplayName { get; set; }

    public string? Description { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }

    [MaxLength(100)] public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
