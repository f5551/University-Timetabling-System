namespace UniversityTimetablingSystem.Domain.Entities;

public class CourseInstructor
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int InstructorId { get; set; }
    public Instructor? Instructor { get; set; }
    
    public UniversityTimetablingSystem.Domain.Enums.InstructorSessionType SessionType { get; set; } = UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory;
    public bool IsPrimary { get; set; } = true;
}
