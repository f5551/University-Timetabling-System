using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Group
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(20)] public string Code { get; set; } = string.Empty;
    public int? ProgramId { get; set; }
    public Program? Program { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public int Year { get; set; } = 1;
    public int Section { get; set; } = 1;
    public int StudentsCount { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
