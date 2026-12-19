using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Department
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    [Required, MaxLength(20)] public string Code { get; set; } = string.Empty;
    public int? CollegeId { get; set; }
    public College? College { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Program> Programs { get; set; } = new List<Program>();
}
