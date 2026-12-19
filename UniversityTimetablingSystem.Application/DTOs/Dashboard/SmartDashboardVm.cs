using System.Collections.Generic;

namespace UniversityTimetablingSystem.Application.DTOs.Dashboard;

public class SmartDashboardVm
{
    // The legacy dashboard (if we still need to render it as fallback, though we are replacing it, 
    // the controller had oldDto attached. Let's keep a property just in case to not break DashboardController line 33 for now).
    public DashboardIndexDto? OldDashboardDto { get; set; }

    public SmartDashboardFilterVm Filters { get; set; } = new();
    
    // Dropdowns
    public List<DashboardDropdownItemVm> Semesters { get; set; } = new();
    public List<DashboardDropdownItemVm> Colleges { get; set; } = new();
    public List<DashboardDropdownItemVm> Departments { get; set; } = new();
    public List<DashboardDropdownItemVm> Programs { get; set; } = new();
    public List<DashboardDropdownItemVm> Statuses { get; set; } = new();
    public List<DashboardDropdownItemVm> StudyYears { get; set; } = new();

    // Sections
    public List<DashboardKpiVm> Kpis { get; set; } = new();
    public List<TimetablePipelineItemVm> TimetablePipeline { get; set; } = new();
    public List<DataQualityIssueVm> DataQuality { get; set; } = new();
    public RoomAnalyticsVm Rooms { get; set; } = new();
    public InstructorAnalyticsVm Instructors { get; set; } = new();
    public WeeklyHeatmapVm WeeklyHeatmap { get; set; } = new();
    public UnscheduledDashboardSectionVm Unscheduled { get; set; } = new();
    public ConflictDashboardSectionVm Conflicts { get; set; } = new();
    public ApprovalDashboardSectionVm Approvals { get; set; } = new();
    public List<RecentTimetableVm> RecentTimetables { get; set; } = new();
    public List<SmartInsightVm> SmartInsights { get; set; } = new();
}

public class SmartDashboardFilterVm
{
    public int? SemesterId { get; set; }
    public int? CollegeId { get; set; }
    public int? DepartmentId { get; set; }
    public int? ProgramId { get; set; }
    public int? StudyYear { get; set; }
    public string? Status { get; set; }
    public string? Scope { get; set; }
}

public class DashboardDropdownItemVm
{
    public string Value { get; set; } = "";
    public string Text { get; set; } = "";
}

public class DashboardKpiVm
{
    public string Title { get; set; } = "";
    public int Count { get; set; }
    public string? Subtitle { get; set; }
    public string Icon { get; set; } = "";
    public string Severity { get; set; } = "primary"; // primary, success, warning, danger
    public string? ActionText { get; set; }
    public string? ActionUrl { get; set; }
}

public class TimetablePipelineItemVm
{
    public string Status { get; set; } = "";
    public int Count { get; set; }
    public string CssClass { get; set; } = "";
    public string? ActionUrl { get; set; }
}

public class DataQualityIssueVm
{
    public string Title { get; set; } = "";
    public int Count { get; set; }
    public string Severity { get; set; } = "info"; // critical, warning, info
    public string Description { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public string? ActionText { get; set; }
    public string? ActionUrl { get; set; }
}

public class RoomAnalyticsVm
{
    public int TotalRooms { get; set; }
    public int ActiveRooms { get; set; }
    public int UsedRooms { get; set; }
    public int UnusedRooms { get; set; }
    public int RoomsWithConflicts { get; set; }
    public int OverloadedRooms { get; set; }
    public decimal AverageUtilization { get; set; }
    
    public List<RoomUsageVm> TopRooms { get; set; } = new();
    public List<RoomUsageVm> UnderusedRooms { get; set; } = new();
    public List<RoomTypeUtilizationVm> UtilizationByType { get; set; } = new();
}

public class RoomUsageVm
{
    public string RoomName { get; set; } = "";
    public int SessionsCount { get; set; }
    public decimal UtilizationPercentage { get; set; }
    public string? ActionUrl { get; set; }
}

public class RoomTypeUtilizationVm
{
    public string RoomType { get; set; } = "";
    public int UsedCount { get; set; }
    public int TotalCount { get; set; }
    public decimal UtilizationPercentage { get; set; }
}

public class InstructorAnalyticsVm
{
    public int TotalInstructors { get; set; }
    public int ActiveInstructors { get; set; }
    public int WithoutAvailability { get; set; }
    public int HighLoad { get; set; }
    public int ModerateLoad { get; set; }
    public int LowLoad { get; set; }
    public int NoLoad { get; set; }
    public int WithConflicts { get; set; }
    
    public List<InstructorLoadVm> TopInstructors { get; set; } = new();
    public List<InstructorIssueVm> InstructorIssues { get; set; } = new();
}

public class InstructorLoadVm
{
    public string InstructorName { get; set; } = "";
    public int SessionsCount { get; set; }
    public string LoadLevel { get; set; } = ""; // High, Moderate, Low
    public string? ActionUrl { get; set; }
}

public class InstructorIssueVm
{
    public string InstructorName { get; set; } = "";
    public string IssueType { get; set; } = ""; // NoAvailability, HighLoad
    public string? ActionUrl { get; set; }
}

public class WeeklyHeatmapVm
{
    public List<string> Days { get; set; } = new();
    public List<string> TimeSlots { get; set; } = new();
    public List<WeeklyHeatmapCellVm> Cells { get; set; } = new();
    public int MaxValue { get; set; }
}

public class WeeklyHeatmapCellVm
{
    public string Day { get; set; } = "";
    public int TimeSlotId { get; set; }
    public string TimeSlotLabel { get; set; } = "";
    public int Count { get; set; }
    public string IntensityClass { get; set; } = ""; // heatmap-cell--0 to heatmap-cell--max
    public string? ActionUrl { get; set; }
}

public class UnscheduledDashboardSectionVm
{
    public int TotalUnscheduled { get; set; }
    public int AffectedTimetables { get; set; }
    public int AffectedCourses { get; set; }
    
    public List<UnscheduledReasonVm> Reasons { get; set; } = new();
    public List<TimetableProblemVm> TopTimetables { get; set; } = new();
    public List<CourseProblemVm> TopCourses { get; set; } = new();
}

public class UnscheduledReasonVm
{
    public string Reason { get; set; } = "";
    public int Count { get; set; }
}

public class TimetableProblemVm
{
    public int TimetableId { get; set; }
    public string TimetableName { get; set; } = "";
    public int IssueCount { get; set; }
    public string? ActionUrl { get; set; }
}

public class CourseProblemVm
{
    public int CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public int IssueCount { get; set; }
    public string? ActionUrl { get; set; }
}

public class ConflictDashboardSectionVm
{
    public int TotalConflicts { get; set; }
    public int TimetablesWithConflicts { get; set; }
    public int RoomConflicts { get; set; }
    public int InstructorConflicts { get; set; }
    public int GroupConflicts { get; set; }
    public int LabSubgroupConflicts { get; set; }
    public int GlobalConflicts { get; set; }
    
    public List<ConflictMiniVm> TopConflicts { get; set; } = new();
}

public class ConflictMiniVm
{
    public string Description { get; set; } = "";
    public string Type { get; set; } = "";
    public string Severity { get; set; } = "";
    public string? ActionUrl { get; set; }
}

public class ApprovalDashboardSectionVm
{
    public int PendingAtHead { get; set; }
    public int PendingAtQuality { get; set; }
    public int PendingAtDean { get; set; }
    public int WaitingForPreviousApproval { get; set; }
    public int NeedsRevision { get; set; }
    public int ApprovedNotPublished { get; set; }
    public int UnderReviewTotal { get; set; }
    
    public List<ApprovalQueueMiniVm> PendingItems { get; set; } = new();
}

public class ApprovalQueueMiniVm
{
    public int TimetableId { get; set; }
    public string TimetableName { get; set; } = "";
    public string CurrentStage { get; set; } = "";
    public string? ActionUrl { get; set; }
}

public class RecentTimetableVm
{
    public int TimetableId { get; set; }
    public string Name { get; set; } = "";
    public string Program { get; set; } = "";
    public string Semester { get; set; } = "";
    public string StudyYear { get; set; } = "";
    public string Status { get; set; } = "";
    public string StatusCssClass { get; set; } = "";
    
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public int Conflicts { get; set; }
    public int RoomsUsed { get; set; }
    public int Instructors { get; set; }
    public int Groups { get; set; }
    public int CompletionPercentage { get; set; }
    
    public string ApprovalProgress { get; set; } = "";
    
    public string? DetailsUrl { get; set; }
    public string? ConflictsUrl { get; set; }
    public string? UnscheduledUrl { get; set; }
    public string? ApprovalUrl { get; set; }
    public string? PrintUrl { get; set; }
}

public class SmartInsightVm
{
    public string Type { get; set; } = ""; // Recommendation, Warning, Info
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string Severity { get; set; } = "info"; 
    public string? ActionText { get; set; }
    public string? ActionUrl { get; set; }
}

// Drilldown ViewModels
public class DashboardDataHealthDetailVm
{
    public string IssueType { get; set; } = "";
    public string Title { get; set; } = "";
    public List<DashboardDataHealthAffectedItemVm> AffectedItems { get; set; } = new();
}

public class DashboardDataHealthAffectedItemVm
{
    public string ItemName { get; set; } = "";
    public string Subtext1 { get; set; } = "";
    public string Subtext2 { get; set; } = "";
    public string? ActionUrl { get; set; }
    public string? ActionText { get; set; }
}

public class DashboardGeneratedTimetableVm
{
    public string TimetableName { get; set; } = "";
    public string ProgramName { get; set; } = "";
    public string StudyYear { get; set; } = "";
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public int Conflicts { get; set; }
    public string? ActionUrl { get; set; }
}

public class DashboardUnscheduledSessionDetailVm
{
    public string TimetableName { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string ProgramName { get; set; } = "";
    public string StudyYear { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? ActionUrl { get; set; }
}
