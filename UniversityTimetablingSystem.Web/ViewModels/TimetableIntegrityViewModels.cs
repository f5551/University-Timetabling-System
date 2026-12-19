using System;
using System.Collections.Generic;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class TimetableIndexFilterVm
{
    public int? SemesterId { get; set; }
    public int? ProgramId { get; set; }
    public int? StudyYear { get; set; }
    public string? Status { get; set; }
}

public class TimetableIndexHealthSummaryVm
{
    public int TotalTimetables { get; set; }
    public int ResourceHoldingCount { get; set; }
    public int CleanCount { get; set; }
    public int CriticalIssuesCount { get; set; }
    public int WarningsCount { get; set; }
    public int UnscheduledSessionsCount { get; set; }
    public int PendingApprovalCount { get; set; }
    public int PublishedCount { get; set; }
    public double AverageCompletion { get; set; }
    public int NeedsCheckCount { get; set; }
    
    // For the Health Strip
    public DateTime? LastScanTime { get; set; }
    public int ScannedTimetablesCount { get; set; }
}

public class TimetableIntegrityIssueVm
{
    public int TimetableId { get; set; }
    public string TimetableName { get; set; } = string.Empty;
    public string TimetableStatus { get; set; } = string.Empty;
    public string ProgramCode { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string? StudyYear { get; set; }
    
    public string IssueType { get; set; } = string.Empty; // "Conflict", "Unscheduled"
    public string Severity { get; set; } = string.Empty; // "Critical", "Warning"
    
    public string? CourseCode { get; set; }
    public string? InstructorName { get; set; }
    public string? RoomCode { get; set; }
    public string? GroupName { get; set; }
    public string? Day { get; set; }
    public string? TimeSlot { get; set; }
    
    public string ShortReason { get; set; } = string.Empty;
    public string? SuggestedFix { get; set; }
}

public class TimetableIntegrityScanResultVm
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    
    public TimetableIndexHealthSummaryVm Summary { get; set; } = new();
    
    public List<TimetableIntegrityIssueVm> CriticalIssues { get; set; } = new();
    public List<TimetableIntegrityIssueVm> Warnings { get; set; } = new();
    public List<TimetableIntegrityIssueVm> UnscheduledSessions { get; set; } = new();
    
    public List<int> CleanTimetableIds { get; set; } = new();
    public List<int> StaleTimetableIds { get; set; } = new();
    
    // Quick lookup for updating table badges via JS: TimetableId -> "Clean", "Critical", "Warning", "Unscheduled", "Stale"
    public Dictionary<int, string> TimetableHealthStatuses { get; set; } = new();
}
