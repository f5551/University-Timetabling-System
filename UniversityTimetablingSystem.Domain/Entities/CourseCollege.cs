namespace UniversityTimetablingSystem.Domain.Entities;

public class CourseCollege
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int CollegeId { get; set; }
    public College? College { get; set; }
}
