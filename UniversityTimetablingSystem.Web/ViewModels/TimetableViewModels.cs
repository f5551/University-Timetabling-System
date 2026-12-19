using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class TimetablesIndexVm
{
    public int TotalTimetables { get; set; }
    public int DraftCount { get; set; }
    public int GeneratedCount { get; set; }
    public int PublishedCount { get; set; }
    public int WithConflictsCount { get; set; }
    public int AverageCompletion { get; set; }
    public string? SearchTerm { get; set; }
    public int? SelectedSemesterId { get; set; }
    public int? SelectedProgramId { get; set; }
    public string? SelectedStatus { get; set; }
    public bool OnlyConflicts { get; set; }
    public int? SelectedStudyYear { get; set; }
    public bool? HasConflicts { get; set; }
    public bool? HasUnscheduled { get; set; }
    public List<Semester> Semesters { get; set; } = new();
    public List<Domain.Entities.Program> Programs { get; set; } = new();
    public List<TimetableListItemVm> Timetables { get; set; } = new();
}

public class TimetableListItemVm
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? SemesterName { get; set; }
    public int? ProgramId { get; set; }
    public string? ProgramName { get; set; }
    public TimetableStatus Status { get; set; }
    public bool HasEntries { get; set; }
    public string DisplayStatus => HasEntries && Status == TimetableStatus.Draft ? "Generated" : Status.ToString();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int CompletionPercentage { get; set; }
    public int ScheduledSessionsCount { get; set; }
    public int UnscheduledSessionsCount { get; set; }
    public int ConflictsCount { get; set; }
    public int CriticalConflictsCount { get; set; }
    public int WarningConflictsCount { get; set; }
    public bool CanGenerate => Status != TimetableStatus.Archived;
    public bool CanPublish => HasEntries && Status == TimetableStatus.Draft;
    public bool CanUnpublish => Status == TimetableStatus.Published;
    public bool CanDelete => Status != TimetableStatus.Published;
    public List<UniversityTimetablingSystem.Domain.Entities.TimetableApprovalDecision> ApprovalMatrix { get; set; } = new();

    public List<string> MatchSummaries { get; set; } = new();
    public string? SearchQuery { get; set; }
}

public class TimetableCreateVm
{
    [Required(ErrorMessage = "Name is required."), MaxLength(200)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Semester is required."), Range(1, int.MaxValue, ErrorMessage = "Semester is required.")]
    public int SemesterId { get; set; }

    [Required(ErrorMessage = "Program is required."), Range(1, int.MaxValue, ErrorMessage = "Program is required.")]
    public int ProgramId { get; set; }

    [MaxLength(1000)] public string? Notes { get; set; }
    
    [Required(ErrorMessage = "Study Year is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Study Year is required.")]
    public int? StudyYear { get; set; }
    
    // Will be populated via AJAX form submission
    public List<int> SelectedGroupIds { get; set; } = new();
    public List<int> AllowedTimeSlotIds { get; set; } = new();

    public bool SetAsActiveDraft { get; set; }
    public bool CreateAndGenerate { get; set; }

    public string? LabSplitPlanJson { get; set; }
    public bool IsLabSplitPlanAdopted { get; set; }
    public string? LabSplitInputSignature { get; set; }

    // Comma-separated day names submitted from checkboxes
    public List<string> AllowedDays { get; set; } = new()
    {
        "Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday"
    };

    // Scheduling Rules
    [Range(1, 12, ErrorMessage = "Max hours must be between 1 and 12.")]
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

    // Generation Behavior
    public string GenerationBehavior { get; set; } = "GenerateOnlyMissing";

    // Readiness Check Rules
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

public class TimetableDetailsVm
{
    public Timetable Timetable { get; set; } = null!;
    public string DisplayStatus { get; set; } = "Draft";
    public List<DayOfWeekEnum> AllowedDays { get; set; } = new();
    public int? ProgramId { get; set; }
    public string? ProgramName { get; set; }
    
    public List<ActivityLog> ActivityLogs { get; set; } = new();

    public int CompletionPercentage { get; set; }
    public int TotalSessions { get; set; }
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public int ConflictsCount { get; set; }
    public int RoomsUsedCount { get; set; }
    public int InstructorsUsedCount { get; set; }
    public int GroupsCoveredCount { get; set; }

    // Phase 2: Approval UI
    public bool HasActiveApprovalRequest { get; set; }
    public bool CanSubmitForApproval { get; set; }
    public bool CanResubmitForApproval { get; set; }
    public bool CanPublishApproved { get; set; }
    public UniversityTimetablingSystem.Domain.Enums.ApprovalRequestStatus CurrentApprovalRequestStatus { get; set; }
    public List<UniversityTimetablingSystem.Domain.Entities.TimetableApprovalDecision> ApprovalMatrix { get; set; } = new();
    public List<UniversityTimetablingSystem.Domain.Entities.TimetableApprovalRequest> ApprovalHistory { get; set; } = new();
    public bool HasReviewApprovalPermission { get; set; }
    public UniversityTimetablingSystem.Domain.Entities.TimetableApprovalDecision? ReviewerDecision { get; set; }
    public int? LatestGenerationRunId { get; set; }
    public DateTime? LatestGenerationStartedAt { get; set; }
    public string? LatestGenerationStatus { get; set; }
    
    public List<UniversityTimetablingSystem.Domain.Entities.TimetableLabSubgroup> LabSubgroups { get; set; } = new();

    public List<TimeSlot> TimeSlots { get; set; } = new();
    public List<GroupLoadAnalysisVm> GroupLoads { get; set; } = new();
    public List<DayOfWeekEnum> Days { get; set; } = new();
    public List<TimetableSessionVm> Sessions { get; set; } = new();
    
    public List<UnscheduledItemVm> UnscheduledItems { get; set; } = new();
    
    public ScheduleConflictSummaryVm ConflictSummary { get; set; } = new();
    public List<UniversityTimetablingSystem.Domain.Entities.ScheduleConflict> ConflictsList { get; set; } = new();
    
    // Print Approval Footer
    public List<ApprovalFooterItemVm> PrintApprovalFooter { get; set; } = new();
    public bool ShowPrintApprovalAlert { get; set; }

    // Filter dropdown source data
    public List<Course> Courses { get; set; } = new();
    public List<Group> Groups { get; set; } = new();
    public List<Instructor> Instructors { get; set; } = new();
    public List<Room> Rooms { get; set; } = new();
    public List<Domain.Entities.Program> Programs { get; set; } = new();
    public List<Department> Departments { get; set; } = new();

    public Dictionary<int, List<TimetableSessionVm>> ByGroup { get; set; } = new();
    public Dictionary<int, List<TimetableSessionVm>> ByInstructor { get; set; } = new();
    public Dictionary<int, List<TimetableSessionVm>> ByRoom { get; set; } = new();
    public Dictionary<int, List<TimetableSessionVm>> ByProgram { get; set; } = new();

    public string? HighlightQuery { get; set; }
}

public class TimetableSessionVm
{
    public int Id { get; set; }
    public bool IsHighlighted { get; set; }
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int GroupId { get; set; }
    public string GroupCode { get; set; } = "";
    
    public int? TimetableLabSubgroupId { get; set; }
    public string? TimetableLabSubgroupName { get; set; }
    
    public string DisplayGroupName => !string.IsNullOrEmpty(TimetableLabSubgroupName) ? TimetableLabSubgroupName : GroupCode;
    public string? MainGroupName => !string.IsNullOrEmpty(TimetableLabSubgroupName) ? GroupCode : null;
    
    public int GroupStudentCount { get; set; }
    public int? LabSubgroupStudentCount { get; set; }
    public int DisplayStudentCount => LabSubgroupStudentCount ?? GroupStudentCount;
    
    public int? InstructorId { get; set; }
    public string InstructorName { get; set; } = "";
    public string InstructorCode { get; set; } = "";
    public int RoomId { get; set; }
    public string RoomCode { get; set; } = "";
    public string RoomName { get; set; } = "";
    public DayOfWeekEnum Day { get; set; }
    public int TimeSlotId { get; set; }
    public string TimeSlotDisplay { get; set; } = "";
    public CourseType SessionType { get; set; }
    public int DurationMinutes { get; set; } = 120;
    public string? Notes { get; set; }
    public int? ProgramId { get; set; }
    public string? ProgramName { get; set; }
    public int? DepartmentId { get; set; }
    public bool HasConflict { get; set; }
    public string? ConflictNotes { get; set; }
}

public class TimetableConflictVm
{
    public string Type { get; set; } = "";
    public int SessionId { get; set; }
    public string Description { get; set; } = "";
    public string? SuggestedFix { get; set; }
}

public class UnscheduledItemVm
{
    public int? Id { get; set; }
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int GroupId { get; set; }
    public string GroupCode { get; set; } = "";
    
    public int? TimetableLabSubgroupId { get; set; }
    public string? TimetableLabSubgroupName { get; set; }
    
    public string DisplayGroupName => !string.IsNullOrEmpty(TimetableLabSubgroupName) ? TimetableLabSubgroupName : GroupCode;
    public string? MainGroupName => !string.IsNullOrEmpty(TimetableLabSubgroupName) ? GroupCode : null;
    public int? DisplayStudentCount { get; set; }
    
    public int? InstructorId { get; set; }
    public string? InstructorName { get; set; }
    public int Required { get; set; }
    public int Scheduled { get; set; }
    public int Missing { get; set; }
    public string SessionType { get; set; } = "Unknown";
    public int? SessionIndex { get; set; }
    public string? RequiredRoomType { get; set; }
    public string? FailureReasonCode { get; set; }
    public string? FailureReasonTitle { get; set; }
    public string? FailureReasonDetails { get; set; }
    public int TriedDaysCount { get; set; }
    public int TriedTimeSlotsCount { get; set; }
    public int TriedRoomsCount { get; set; }
    public int TriedInstructorsCount { get; set; }
    public string? Reason { get; set; }
}

public class SessionFormVm : IValidatableObject
{
    public int? Id { get; set; }
    public int? UnscheduledSessionId { get; set; }
    public int? SessionIndex { get; set; }
    [Required] public int TimetableId { get; set; }
    [Required] public int CourseId { get; set; }
    [Required] public int GroupId { get; set; }
    public int? InstructorId { get; set; }
    [Required] public int RoomId { get; set; }
    [Required] public DayOfWeekEnum Day { get; set; }
    [Required] public int TimeSlotId { get; set; }
    public CourseType SessionType { get; set; } = CourseType.Theory;
    public string DurationMinutes { get; set; } = "120";

    public int? TimetableLabSubgroupId { get; set; }
    public string? TimetableLabSubgroupName { get; set; }
    public string? MainGroupName { get; set; }
    public string? DisplayGroupName { get; set; }
    public int? DisplayStudentCount { get; set; }
    
    public List<AvailableLabSubgroup> AvailableLabSubgroups { get; set; } = new();

    public int ParsedDurationMinutes
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DurationMinutes)) return 120;
            string output = DurationMinutes.Replace("٠", "0").Replace("١", "1").Replace("٢", "2").Replace("٣", "3").Replace("٤", "4")
                                           .Replace("٥", "5").Replace("٦", "6").Replace("٧", "7").Replace("٨", "8").Replace("٩", "9");
            return int.TryParse(output, out int result) && result > 0 ? result : 0;
        }
    }
    [MaxLength(500)] public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ParsedDurationMinutes <= 0)
        {
            yield return new ValidationResult("Invalid duration format. Must be a number.", new[] { nameof(DurationMinutes) });
        }
    }
}

public class AvailableLabSubgroup
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int StudentCount { get; set; }
    public bool IsCurrent { get; set; }
    public string? RecommendedRoomName { get; set; }
}

public class CheckReadinessRequest
{
    public int? TimetableId { get; set; }
    public int SemesterId { get; set; }
    public int ProgramId { get; set; }
    public int? StudyYear { get; set; }
    public List<int> SelectedGroupIds { get; set; } = new();
    public List<string> AllowedDays { get; set; } = new();
    public List<int> AllowedTimeSlotIds { get; set; } = new();
    public bool AllowUnassignedInstructor { get; set; } = false;
    public bool IncludeUnlinkedCoursesForAllProgramGroups { get; set; } = false;
    public string? LabSplitPlanJson { get; set; }
    public bool RespectInstructorAvailability { get; set; }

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
    public int? MaxHoursPerGroupPerDay { get; set; }
}

public class GroupLoadAnalysisVm
{
    public string GroupCode { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public int AvailableSlots { get; set; }
    public int RequiredSessions { get; set; }
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public double LoadPercentage { get; set; }
    public string Status { get; set; } = "OK";
}

public class ManualEditValidationResult
{
    public bool IsValid => !HasCriticalConflicts;
    public bool HasCriticalConflicts { get; set; }
    public List<ManualEditIssue> Issues { get; set; } = new();
    public List<SuggestedRoomVm> SuggestedRooms { get; set; } = new();
}

public class ManualEditIssue
{
    public string Severity { get; set; } = "Warning"; // Critical, Warning
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public string? RelatedEntity { get; set; }
    public int? RelatedScheduleEntryId { get; set; }
    public string? ConflictSource { get; set; }
    public string? SuggestedFix { get; set; }
}

public class SuggestedRoomVm
{
    public int RoomId { get; set; }
    public string RoomName { get; set; } = "";
    public int Capacity { get; set; }
    public string Type { get; set; } = "";
}

public class TimetableApprovalQueueVm
{
    public int TimetableId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ProgramName { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public int? StudyYear { get; set; }
    public DateTime SubmittedAt { get; set; }
    public UniversityTimetablingSystem.Domain.Enums.ApprovalDecisionStatus MyDecisionStatus { get; set; }
}

public class ApprovalFooterItemVm
{
    public string RoleKey { get; set; } = "";
    public string RoleName { get; set; } = "";
    public string DecisionStatus { get; set; } = "Pending";
    public string? ApproverName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? Comment { get; set; }
    public string BadgeCssClass { get; set; } = "badge-warning";
    public string DisplayText { get; set; } = "Pending";
}


public class AdoptedLabSplitPlanVm
{
    public string? InputSignature { get; set; }
    public string? GeneratedAtUtc { get; set; }
    public int TotalPracticalCourses { get; set; }
    public int GroupsNeedingSplit { get; set; }
    public int TotalSubgroups { get; set; }
    public int TotalWastedSeats { get; set; }
}
