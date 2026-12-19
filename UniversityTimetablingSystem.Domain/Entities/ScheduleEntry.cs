using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class ScheduleEntry
{
    public int Id { get; set; }
    public int TimetableId { get; set; }
    public Timetable? Timetable { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int? ProgramCoursePlanItemId { get; set; }
    public ProgramCoursePlanItem? ProgramCoursePlanItem { get; set; }
    public int? InstructorId { get; set; }
    public Instructor? Instructor { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public int GroupId { get; set; }
    public Group? Group { get; set; }
    public int? TimetableLabSubgroupId { get; set; }
    public TimetableLabSubgroup? TimetableLabSubgroup { get; set; }
    public int TimeSlotId { get; set; }
    public TimeSlot? TimeSlot { get; set; }
    public DayOfWeekEnum Day { get; set; }
    public int DurationMinutes { get; set; } = 90;
    [MaxLength(500)] public string? Notes { get; set; }
    public bool HasConflict { get; set; }
    public string? ConflictNotes { get; set; }
    public bool IsManualOverride { get; set; } = false;
    public bool IsPractical { get; set; } = false;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string LogicalSessionKey { get; set; } = string.Empty;
}
