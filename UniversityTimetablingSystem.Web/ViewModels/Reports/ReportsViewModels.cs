using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace UniversityTimetablingSystem.Web.ViewModels.Reports;

public class ReportFilterBase
{
    public int? SemesterId { get; set; }
    public int? ProgramId { get; set; }
    public int? StudyYear { get; set; }
    public int? DepartmentId { get; set; }
    public int? TimetableId { get; set; }
    public int? InstructorId { get; set; }
    public int? GroupId { get; set; }
    public int? CourseId { get; set; }
    public RoomType? RoomType { get; set; }
    public string? StatusFilter { get; set; }
    
    public List<SelectListItem> Semesters { get; set; } = new();
    public List<SelectListItem> Programs { get; set; } = new();
    public List<SelectListItem> Departments { get; set; } = new();
    public List<SelectListItem> Timetables { get; set; } = new();
    public List<SelectListItem> Instructors { get; set; } = new();
    public List<SelectListItem> Groups { get; set; } = new();
    public List<SelectListItem> Courses { get; set; } = new();
    
    public string GetSemesterName(int id) => Semesters.FirstOrDefault(s => s.Value == id.ToString())?.Text ?? "-";
    public string GetProgramName(int id) => Programs.FirstOrDefault(s => s.Value == id.ToString())?.Text ?? "-";
    public string GetTimetableName(int id) => Timetables.FirstOrDefault(s => s.Value == id.ToString())?.Text ?? "-";
}

// 1. Program Course Assignment
public class ProgramCourseAssignmentReportVm : ReportFilterBase
{
    public int TotalCourses { get; set; }
    public int AssignedCourses { get; set; }
    public int UnassignedCourses { get; set; }
    public int CoursesWithGroups { get; set; }
    public int CoursesWithoutGroups { get; set; }
    public int TotalRequiredSessions { get; set; }
    
    public List<ProgramCourseAssignmentItem> Items { get; set; } = new();
}

public class ProgramCourseAssignmentItem
{
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int StudyYear { get; set; }
    public string SemesterName { get; set; } = "";
    public string PlanSource { get; set; } = "";
    public int TheoryHours { get; set; }
    public int PracticalHours { get; set; }
    public int LabHours { get; set; }
    public int RequiredSessions { get; set; }
    public string AssignedInstructor { get; set; } = "";
    public string LinkedGroups { get; set; } = "";
    public string RequiredRoomType { get; set; } = "";
    public string Status { get; set; } = "";
    public string Source { get; set; } = "";
}

// 2. Program Readiness
public class ProgramReadinessReportVm : ReportFilterBase
{
    public string ReadinessStatus { get; set; } = "Not Ready";
    public int CriticalProblems { get; set; }
    public int Warnings { get; set; }
    public int CoursesWithoutInstructor { get; set; }
    public int CoursesWithoutGroups { get; set; }
    public int HighLoadGroups { get; set; }
    
    public List<string> CriticalIssuesList { get; set; } = new();
    public List<string> WarningsList { get; set; } = new();
}

// 3. Courses By Program
public class CoursesByProgramReportVm : ReportFilterBase
{
    public List<CoursesByProgramItem> Items { get; set; } = new();
}

public class CoursesByProgramItem
{
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public int StudyYear { get; set; }
    public string SemesterName { get; set; } = "";
    public string PlanSource { get; set; } = "";
    public int TheoryHours { get; set; }
    public int PracticalHours { get; set; }
    public string SessionType { get; set; } = "";
    public string RequiredRoomType { get; set; } = "";
    public string LinkedGroups { get; set; } = "";
    public string Instructor { get; set; } = "";
}

// 4. Instructor Assignments
public class InstructorAssignmentsReportVm : ReportFilterBase
{
    public List<InstructorAssignmentItem> Items { get; set; } = new();
}

public class InstructorAssignmentItem
{
    public string InstructorName { get; set; } = "";
    public string AcademicTitle { get; set; } = "";
    public string AssignedCourses { get; set; } = "";
    public string Programs { get; set; } = "";
    public string StudentGroups { get; set; } = "";
    public int WeeklyHours { get; set; }
    public int NumberOfSessions { get; set; }
    public string AvailabilityStatus { get; set; } = "";
    public string Notes { get; set; } = "";
}

// 5. Instructor Workload
public class InstructorWorkloadReportVm : ReportFilterBase
{
    public List<InstructorWorkloadItem> Items { get; set; } = new();
}

public class InstructorWorkloadItem
{
    public string InstructorName { get; set; } = "";
    public int MaxWeeklyHours { get; set; }
    public int AssignedWeeklyHours { get; set; }
    public int ScheduledSessions { get; set; }
    public double LoadPercentage { get; set; }
    public string Status { get; set; } = "";
    public string Notes { get; set; } = "";
}

// 6. Room Utilization
public class RoomUtilizationReportVm : ReportFilterBase
{
    public bool IsCumulative { get; set; }
    public List<RoomUtilizationItem> Items { get; set; } = new();
}

public class RoomUtilizationItem
{
    public string RoomCode { get; set; } = "";
    public string RoomName { get; set; } = "";
    public string RoomType { get; set; } = "";
    public int Capacity { get; set; }
    public bool IsActive { get; set; }
    public int ScheduledSessions { get; set; }
    public int UsedTimeSlots { get; set; }
    public int MaxAvailableSlots { get; set; }
    public double UtilizationPercentage { get; set; }
    public int MaxOccupancy { get; set; }
    public int AverageOccupancy { get; set; }
    public string Issues { get; set; } = "";
    public string Status { get; set; } = "";
}

// 7. Student Group Load
public class StudentGroupLoadReportVm : ReportFilterBase
{
    public List<StudentGroupLoadItem> Items { get; set; } = new();
}

public class StudentGroupLoadItem
{
    public string StudentGroup { get; set; } = "";
    public string Program { get; set; } = "";
    public int StudyYear { get; set; }
    public int RequiredSessions { get; set; }
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public int WeeklyHours { get; set; }
    public string DailyLoadSummary { get; set; } = "";
    public double LoadPercentage { get; set; }
    public string Status { get; set; } = "";
}

// 8. Unscheduled Sessions
public class UnscheduledSessionsReportVm : ReportFilterBase
{
    public List<UnscheduledSessionItem> Items { get; set; } = new();
}

public class UnscheduledSessionItem
{
    public string Course { get; set; } = "";
    public int? StudyYear { get; set; }
    public string SemesterName { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string SessionType { get; set; } = "";
    public string StudentGroup { get; set; } = "";
    public string? TimetableLabSubgroupName { get; set; }
    
    public string DisplayGroupName => !string.IsNullOrEmpty(TimetableLabSubgroupName) ? TimetableLabSubgroupName : StudentGroup;
    public string? MainGroupName => !string.IsNullOrEmpty(TimetableLabSubgroupName) ? StudentGroup : null;
    
    public string Instructor { get; set; } = "";
    public string Reason { get; set; } = "";
    public string SuggestedAction { get; set; } = "";
}

// 9. Conflicts
public class ConflictsReportVm : ReportFilterBase
{
    public List<ConflictItem> Items { get; set; } = new();
}

public class ConflictItem
{
    public string ConflictType { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Day { get; set; } = "";
    public string Time { get; set; } = "";
    public string AffectedResource { get; set; } = "";
    public string AffectedSessions { get; set; } = "";
    public bool BlocksPublishing { get; set; }
}

// 10. Timetable Quality
public class TimetableQualityReportVm : ReportFilterBase
{
    public double CompletionPercentage { get; set; }
    public int TotalRequiredSessions { get; set; }
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public int CriticalConflicts { get; set; }
    public int WarningConflicts { get; set; }
    public int RoomsUsed { get; set; }
    public int InstructorsUsed { get; set; }
    public int GroupsCovered { get; set; }
    public string PublishStatus { get; set; } = "";
    public string OverallRating { get; set; } = "";
}

// ---------------------------------------------------------
// PRINT METADATA VIEWMODELS
// ---------------------------------------------------------

public class ReportFilterItemVm
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

public class ReportSummaryItemVm
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
    public string? Hint { get; set; }
    public string? Severity { get; set; } // e.g. success, warning, danger, info
}

public class ReportPrintMetadataVm
{
    public string ReportTitle { get; set; } = "";
    public string ReportDescription { get; set; } = "";
    public string ReportCategory { get; set; } = "";
    public DateTime PrintedAt { get; set; } = DateTime.Now;
    public string PrintedBy { get; set; } = "";
    
    public string? SemesterName { get; set; }
    public string? ProgramName { get; set; }
    public int? StudyYear { get; set; }
    public string? ScopeLabel { get; set; }
    
    public List<ReportFilterItemVm> AppliedFilters { get; set; } = new();
    public List<ReportSummaryItemVm> SummaryItems { get; set; } = new();
}

