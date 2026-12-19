using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Course
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    [Required, MaxLength(20)] public string Code { get; set; } = string.Empty;
    public int LectureHours { get; set; } = 3;
    public int LabHours { get; set; }
    public int SessionsPerWeek { get; set; } = 1;
    public int LabSessionsPerWeek { get; set; } = 0;
    public int SessionDurationMinutes { get; set; } = 90;
    public int StudyYear { get; set; } = 1;
    public CourseType Type { get; set; } = CourseType.Theory;
    public RoomType? RequiredRoomType { get; set; }
    public int? AssignedInstructorId { get; set; }
    public Instructor? AssignedInstructor { get; set; }

    public bool RequiresProjector { get; set; }
    public bool RequiresComputers { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;



    public int TutorialHours { get; set; } = 0;
    public RoomType? PracticalRoomType { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int PracticalHours { get => LabHours; set => LabHours = value; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int TheorySessionsPerWeek { get => SessionsPerWeek; set => SessionsPerWeek = value; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public int PracticalSessionsPerWeek { get => LabSessionsPerWeek; set => LabSessionsPerWeek = value; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public RoomType? TheoryRoomType { get => RequiredRoomType; set => RequiredRoomType = value; }

    public ICollection<CourseGroup> CourseGroups { get; set; } = new List<CourseGroup>();
    public ICollection<CourseProgram> CoursePrograms { get; set; } = new List<CourseProgram>();
    public ICollection<CourseInstructor> CourseInstructors { get; set; } = new List<CourseInstructor>();
    public ICollection<CourseCollege> CourseColleges { get; set; } = new List<CourseCollege>();
    public ICollection<CourseDepartment> CourseDepartments { get; set; } = new List<CourseDepartment>();
    public ICollection<CourseSemester> CourseSemesters { get; set; } = new List<CourseSemester>();
    public ICollection<ProgramCoursePlanItem> ProgramCoursePlanItems { get; set; } = new List<ProgramCoursePlanItem>();
}

public class CourseGroup
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int GroupId { get; set; }
    public Group? Group { get; set; }
}

public static class CourseExtensions
{
    public static void UpdateSessionsCount(this Course course)
    {
        // Theory Hours = Lecture + Tutorial
        int theoryHours = course.LectureHours + course.TutorialHours;
        if (theoryHours == 0)
        {
            course.SessionsPerWeek = 0;
        }
        else if (theoryHours <= 2)
        {
            course.SessionsPerWeek = 1;
        }
        else if (theoryHours <= 4)
        {
            course.SessionsPerWeek = 2;
        }
        else
        {
            // Fallback for > 4, but should trigger validation error in Readiness
            course.SessionsPerWeek = (int)Math.Ceiling(theoryHours / 2.0);
        }

        // Practical Sessions = Ceiling(PracticalHours / 2.0)
        if (course.LabHours > 0)
        {
            course.LabSessionsPerWeek = (int)Math.Ceiling(course.LabHours / 2.0);
        }
        else
        {
            course.LabSessionsPerWeek = 0;
        }
    }

    public static bool IsEligibleForLabSplit(this Course course)
    {
        // Must have actual practical/lab hours or sessions
        if (course.LabHours <= 0 && course.LabSessionsPerWeek <= 0)
        {
            return false;
        }

        // Pure theory courses are not eligible
        if (course.Type == CourseType.Theory)
        {
            return false;
        }

        return true;
    }
}

