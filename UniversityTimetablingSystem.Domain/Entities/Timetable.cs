using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class Timetable
{
    public int Id { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }

    public int? ProgramId { get; set; }
    public Program? Program { get; set; }

    [MaxLength(300)]
    public string AllowedDays { get; set; } = "Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday";

    public TimetableStatus Status { get; set; } = TimetableStatus.Draft;
    [MaxLength(1000)] public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // --- New Scheduling Configuration ---
    public int? StudyYear { get; set; }
    
    // Comma-separated Group IDs
    public string? SelectedGroupIds { get; set; }
    
    // Comma-separated TimeSlot IDs
    public string? AllowedTimeSlotIds { get; set; }
    
    // Scheduling Rules
    public int MaxHoursPerGroupPerDay { get; set; } = 6;
    public bool RespectInstructorAvailability { get; set; } = true;
    public bool RespectRoomCapacity { get; set; } = true;
    public bool RespectRoomType { get; set; } = true;
    public bool AvoidSameCourseSameDay { get; set; } = true;
    public bool AvoidConsecutiveHeavySessions { get; set; } = true;
    public bool BalanceSessionsAcrossWeek { get; set; } = true;
    public bool PreferMorningSlots { get; set; } = false;
    public bool AllowUnassignedInstructor { get; set; } = true;
    public bool AllowFallbackDepartmentInstructor { get; set; } = false;
    public bool IncludeUnlinkedCoursesForAllProgramGroups { get; set; } = false;

    // Generation Behavior: GenerateOnlyMissing, KeepManual, RegenerateEverything
    [MaxLength(100)]
    public string GenerationBehavior { get; set; } = "GenerateOnlyMissing";

    // --- Integrity Scanner & Health Tracking ---
    public DateTime? LastHealthScanTime { get; set; }
    
    [MaxLength(50)]
    public string HealthStatus { get; set; } = "Stale"; // Clean, Critical, Warning, Unscheduled, Stale
    
    public int CriticalIssuesCount { get; set; } = 0;
    public int WarningsCount { get; set; } = 0;
    public int UnscheduledCount { get; set; } = 0;
    public bool IsHealthStale { get; set; } = true;


    public ICollection<ScheduleEntry> Entries { get; set; } = new List<ScheduleEntry>();
    public ICollection<ScheduleConflict> Conflicts { get; set; } = new List<ScheduleConflict>();
    public ICollection<GenerationRun> GenerationRuns { get; set; } = new List<GenerationRun>();
    public ICollection<UnscheduledSession> UnscheduledSessions { get; set; } = new List<UnscheduledSession>();

    public List<DayOfWeekEnum> GetAllowedDaysList()
    {
        if (string.IsNullOrWhiteSpace(AllowedDays)) return new List<DayOfWeekEnum>();
        var result = new List<DayOfWeekEnum>();
        foreach (var s in AllowedDays.Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (Enum.TryParse<DayOfWeekEnum>(s.Trim(), out var d))
                result.Add(d);
        return result;
    }

    public static string SerializeAllowedDays(IEnumerable<string> days)
        => string.Join(",", days.Where(d => !string.IsNullOrWhiteSpace(d)));
}
