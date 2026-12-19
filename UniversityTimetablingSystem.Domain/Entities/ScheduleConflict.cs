using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class ScheduleConflict
{
    public int Id { get; set; }
    
    public int TimetableId { get; set; }
    public Timetable? Timetable { get; set; }

    [Required, MaxLength(100)]
    public string ConflictType { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Severity { get; set; } = string.Empty; // Critical, Warning, Info

    [Required, MaxLength(50)]
    public string Status { get; set; } = "Pending"; // Pending, Resolved, Ignored

    [Required, MaxLength(250)]
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }
    public string? SuggestedAction { get; set; }

    // Nullable relationships to affected data
    public int? AffectedCourseId { get; set; }
    public Course? AffectedCourse { get; set; }

    public int? AffectedInstructorId { get; set; }
    public Instructor? AffectedInstructor { get; set; }

    public int? AffectedRoomId { get; set; }
    public Room? AffectedRoom { get; set; }

    public int? AffectedGroupId { get; set; }
    public Group? AffectedGroup { get; set; }

    public int? AffectedTimeSlotId { get; set; }
    public TimeSlot? AffectedTimeSlot { get; set; }

    [MaxLength(50)]
    public string? DayOfWeek { get; set; }
    
    public DateTime? ConflictDate { get; set; }

    // Direct links to ScheduleEntries that are causing the conflict (e.g. Instructor double booking)
    public int? FirstScheduleEntryId { get; set; }
    public ScheduleEntry? FirstScheduleEntry { get; set; }

    public int? SecondScheduleEntryId { get; set; }
    public ScheduleEntry? SecondScheduleEntry { get; set; }

    // Resolution tracking
    public string? ResolutionNote { get; set; }
    
    public int? ResolvedByUserId { get; set; }
    public User? ResolvedByUser { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
