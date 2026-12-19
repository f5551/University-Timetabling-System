namespace UniversityTimetablingSystem.Domain.Entities;

public class CourseSemester
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }
}
