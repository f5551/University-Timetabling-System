namespace UniversityTimetablingSystem.Domain.Entities;

public class CourseProgram
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int ProgramId { get; set; }
    public Program? Program { get; set; }
}
