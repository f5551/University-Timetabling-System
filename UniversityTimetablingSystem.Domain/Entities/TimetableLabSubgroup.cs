using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class TimetableLabSubgroup
{
    public int Id { get; set; }

    [Required]
    public int TimetableId { get; set; }
    public Timetable Timetable { get; set; } = null!;

    [Required]
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;

    [Required]
    public int ProgramId { get; set; }
    public Program Program { get; set; } = null!;

    [Required]
    public int SemesterId { get; set; }
    public Semester Semester { get; set; } = null!;

    public int? StudyYear { get; set; }

    [Required]
    public int OriginalStudentGroupId { get; set; }
    public Group OriginalStudentGroup { get; set; } = null!;

    [Required, MaxLength(255)]
    public string Name { get; set; } = "";

    [Required]
    public int Sequence { get; set; }

    [Required]
    public int StudentCount { get; set; }

    [Required, MaxLength(50)]
    public string SessionKind { get; set; } = "Lab";

    public int? PracticalInstructorId { get; set; }
    public Instructor? PracticalInstructor { get; set; }

    public int? RecommendedRoomId { get; set; }
    public Room? RecommendedRoom { get; set; }

    public int? RecommendedRoomCapacity { get; set; }

    [Required]
    public int EffectiveLabCapacity { get; set; }

    [Required]
    public int WastedSeats { get; set; }

    [Required]
    public bool IsSplitRequired { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
