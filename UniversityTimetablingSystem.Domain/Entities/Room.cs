using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Room
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string Code { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public RoomType Type { get; set; } = RoomType.LectureHall;
    [MaxLength(100)] public string? Building { get; set; }
    public int? BuildingId { get; set; }
    public Building? BuildingRef { get; set; }
    public int Floor { get; set; }
    [MaxLength(20)] public string? RoomNumber { get; set; }
    public bool HasProjector { get; set; }
    public bool HasComputers { get; set; }
    public bool HasWhiteboard { get; set; } = true;
    public bool IsActive { get; set; } = true;
    [MaxLength(500)] public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
