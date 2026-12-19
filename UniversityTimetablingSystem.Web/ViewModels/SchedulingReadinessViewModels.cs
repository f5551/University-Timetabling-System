namespace UniversityTimetablingSystem.Web.ViewModels;

public class TimetableReadinessRequest
{
    public int? SemesterId { get; set; }
    public int? ProgramId { get; set; }
    public int? StudyYear { get; set; }
    public List<string>? AllowedDays { get; set; }
    public string? SelectedGroupIds { get; set; }
    public List<int>? AllowedTimeSlotIds { get; set; }
    public bool IncludeUnlinkedCoursesForAllProgramGroups { get; set; } = false;
    public bool AllowUnassignedInstructor { get; set; } = false;
    public string? LabSplitPlanJson { get; set; }
    public bool RespectInstructorAvailability { get; set; } = true;

    // Readiness Check Options
    public bool CheckCoursesWithoutLinkedGroups { get; set; } = true;
    public bool CheckCoursesWithoutInstructor { get; set; } = true;
    public bool CheckZeroRequiredSessions { get; set; } = true;
    public bool CheckRoomTypeCompatibility { get; set; } = true;
    public bool CheckGroupCapacityAgainstRooms { get; set; } = true;
    public bool CheckEnoughAvailableSlots { get; set; } = true;
    public bool CheckInstructorAvailabilityConfigured { get; set; } = true;
    public bool CheckTooFewSuitableRooms { get; set; } = true;
    public bool CheckStrictMaxHoursPerDay { get; set; } = true;
    public bool CheckLegacyFallbackPlanItems { get; set; } = true;
}

public class SchedulingReadinessResult
{
    public bool IsReady { get; set; }
    public bool CanGenerate { get; set; }
    public int CriticalCount { get; set; }
    public int WarningCount { get; set; }
    public int ReadyCount { get; set; }
    public List<SchedulingReadinessItem> Items { get; set; } = new();
}

public class SchedulingReadinessItem
{
    public string Level { get; set; } = string.Empty; // Critical, Warning, Ready, Info
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ActionText { get; set; }
    public string? ActionUrl { get; set; }

    // Detailed Diagnostics Extensions
    public int? CourseId { get; set; }
    public string? CourseCode { get; set; }
    public string? CourseName { get; set; }
    
    public int? ProgramId { get; set; }
    public string? ProgramName { get; set; }
    public int? StudyYear { get; set; }
    public int? SemesterId { get; set; }
    public string? SemesterName { get; set; }
    public string? PlanSource { get; set; }
    
    public List<string> SelectedGroups { get; set; } = new();
    public string? InstructorName { get; set; }
    public string? RoomName { get; set; }
    public string? RoomCapacity { get; set; }
    
    public Dictionary<string, string> Details { get; set; } = new();
    public List<string> DetailItems { get; set; } = new();
}
