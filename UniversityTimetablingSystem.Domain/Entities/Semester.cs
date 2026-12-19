using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Semester
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    public SemesterType Type { get; set; } = SemesterType.Fall;
    [Required, MaxLength(20)] public string AcademicYear { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public SemesterStatus Status { get; set; } = SemesterStatus.Upcoming;
    public bool IsCurrent { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Course> Courses { get; set; } = new List<Course>();
    public ICollection<Group> Groups { get; set; } = new List<Group>();
    public ICollection<Timetable> Timetables { get; set; } = new List<Timetable>();
}
