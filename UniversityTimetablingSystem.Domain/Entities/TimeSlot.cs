using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class TimeSlot
{
    public int Id { get; set; }
    [Required, MaxLength(50)] public string Name { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int OrderIndex { get; set; }
    public bool IsActive { get; set; } = true;
}
