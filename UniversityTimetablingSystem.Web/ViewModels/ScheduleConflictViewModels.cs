namespace UniversityTimetablingSystem.Web.ViewModels;

public class ScheduleConflictSummaryVm
{
    public int TotalConflicts { get; set; }
    public int PendingCount { get; set; }
    public int PendingCriticalCount { get; set; }
    public int PendingWarningCount { get; set; }
    public int CriticalCount { get; set; }
    public int WarningCount { get; set; }
    public int InfoCount { get; set; }
    public int ResolvedCount { get; set; }
    public int IgnoredCount { get; set; }
    public int EntriesMarkedWithConflict { get; set; }
    public int EntriesClearedFromConflict { get; set; }
}

public class TimetableConflictListVm
{
    public int TimetableId { get; set; }
    public string TimetableName { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public string? ProgramName { get; set; }
    public string Status { get; set; } = string.Empty;
    public int CriticalConflicts { get; set; }
    public int WarningConflicts { get; set; }
    public int PendingCount { get; set; }
    public int ResolvedCount { get; set; }
    public DateTime? LastChecked { get; set; }
}
