using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Instructor
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string Code { get; set; } = string.Empty;
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(100)] public string? Title { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int MaxHoursPerWeek { get; set; } = 20;
    public Enums.InstructorType Type { get; set; } = Enums.InstructorType.Fixed;
    public Enums.AcademicQualification? AcademicQualification { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int? UserId { get; set; }
    public User? User { get; set; }
    public Enums.InstructorProfileStatus ProfileStatus { get; set; } = Enums.InstructorProfileStatus.NotEntered;

    public ICollection<InstructorAvailability> Availability { get; set; } = new List<InstructorAvailability>();
    public ICollection<CourseInstructor> CourseInstructors { get; set; } = new List<CourseInstructor>();
}
