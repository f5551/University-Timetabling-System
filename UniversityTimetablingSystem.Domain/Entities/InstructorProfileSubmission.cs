using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class InstructorProfileSubmission
{
    public int Id { get; set; }
    public int InstructorId { get; set; }
    public Instructor? Instructor { get; set; }
    
    public int? DepartmentId { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    
    // JSON arrays
    public string? CollegeIdsJson { get; set; }
    public string? DepartmentIdsJson { get; set; }
    public string? ProgramIdsJson { get; set; }
    public string? ProgramYearsJson { get; set; }
    public string? CourseIdsJson { get; set; }
    public string? AvailabilityJson { get; set; }
    
    public InstructorProfileStatus Status { get; set; } = InstructorProfileStatus.PendingApproval;
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}
