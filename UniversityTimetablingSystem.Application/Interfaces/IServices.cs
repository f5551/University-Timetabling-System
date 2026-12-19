using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Application.Interfaces;

// ============== Dashboard ==============
public class OperationsDashboardViewModel
{
    public string? CurrentSemesterName { get; set; }
    public int? CurrentSemesterId { get; set; }

    // KPIs
    public int SchedulingCompletionPct { get; set; }
    public int UnscheduledSessions { get; set; }
    public int TotalConflicts { get; set; }
    public int DataIssues { get; set; }
    public int OverloadedInstructors { get; set; }
    public int ProblemRooms { get; set; }

    // Status section
    public int RequiredSessions { get; set; }
    public int ScheduledSessions { get; set; }

    // Data readiness
    public List<DataIssueItem> DataReadiness { get; set; } = new();

    // Unscheduled list
    public List<UnscheduledSessionItem> UnscheduledList { get; set; } = new();

    // Conflicts
    public List<ConflictItem> Conflicts { get; set; } = new();

    // Heatmap
    public List<HeatmapDay> Heatmap { get; set; } = new();

    // Instructor problems
    public List<InstructorProblemItem> InstructorProblems { get; set; } = new();

    // Room efficiency
    public List<RoomEfficiencyItem> RoomEfficiency { get; set; } = new();

    // Group load
    public List<GroupLoadItem> GroupLoad { get; set; } = new();

    // System overview
    public int TotalColleges { get; set; }
    public int TotalDepartments { get; set; }
    public int TotalPrograms { get; set; }
    public int TotalCourses { get; set; }
    public int TotalInstructors { get; set; }
    public int TotalRooms { get; set; }
    public int TotalGroups { get; set; }
    // Priority Actions (Action Center)
    public List<ActionCenterItem> PriorityActions { get; set; } = new();
}

public class ActionCenterItem
{
    public string Icon { get; set; } = "bi-exclamation-circle";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Severity { get; set; } = "warning";
    public string ActionLabel { get; set; } = "";
    public string ActionUrl { get; set; } = "";
}

public class DataIssueItem { public string Label { get; set; } = ""; public int Count { get; set; } public string Severity { get; set; } = "warning"; public string ActionLabel { get; set; } = ""; public string ActionUrl { get; set; } = ""; }
public class UnscheduledSessionItem { public int? CourseId { get; set; } public string Course { get; set; } = ""; public string Code { get; set; } = ""; public string Group { get; set; } = ""; public string Instructor { get; set; } = ""; public int DurationMin { get; set; } public string RoomType { get; set; } = ""; public string Reason { get; set; } = ""; public string Suggested { get; set; } = ""; public string ActionLabel { get; set; } = ""; public string ActionUrl { get; set; } = ""; }
public class ConflictItem { public string Type { get; set; } = ""; public string Course { get; set; } = ""; public string Group { get; set; } = ""; public string Instructor { get; set; } = ""; public string Room { get; set; } = ""; public string Day { get; set; } = ""; public string TimeSlot { get; set; } = ""; public string Description { get; set; } = ""; public string Fix { get; set; } = ""; public string ActionLabel { get; set; } = ""; public string ActionUrl { get; set; } = ""; }
public class HeatmapDay { public string Day { get; set; } = ""; public List<HeatmapCell> Cells { get; set; } = new(); }
public class HeatmapCell { public string TimeSlot { get; set; } = ""; public int Count { get; set; } }
public class InstructorProblemItem { public int Id { get; set; } public string Name { get; set; } = ""; public int Load { get; set; } public int MaxLoad { get; set; } public string Issue { get; set; } = ""; public string ActionLabel { get; set; } = ""; public string ActionUrl { get; set; } = ""; }
public class RoomEfficiencyItem { public int Id { get; set; } public string Code { get; set; } = ""; public string Name { get; set; } = ""; public double UtilizationPct { get; set; } public string Issue { get; set; } = ""; public string ActionLabel { get; set; } = ""; public string ActionUrl { get; set; } = ""; }
public class GroupLoadItem { public int Id { get; set; } public string Name { get; set; } = ""; public int WeeklyLoad { get; set; } public int Gaps { get; set; } public string BusiestDay { get; set; } = ""; public int CompletionPct { get; set; } public string Status { get; set; } = ""; public string ActionLabel { get; set; } = ""; public string ActionUrl { get; set; } = ""; }
public class ActivityItem { public DateTime At { get; set; } public string User { get; set; } = ""; public string Action { get; set; } = ""; public string Entity { get; set; } = ""; }

// Legacy minimal summary kept for compatibility
public class DashboardSummary
{
    public int TotalColleges { get; set; }
    public int TotalDepartments { get; set; }
    public int TotalPrograms { get; set; }
    public int TotalCourses { get; set; }
    public int TotalInstructors { get; set; }
    public int TotalGroups { get; set; }
    public int TotalRooms { get; set; }
    public int TotalSemesters { get; set; }
    public int TotalTimetables { get; set; }
    public int TotalConflicts { get; set; }
    public string? CurrentSemesterName { get; set; }
    public List<RoomLoadItem> RoomUtilization { get; set; } = new();
    public List<InstructorLoadItem> InstructorLoad { get; set; } = new();
}
public class RoomLoadItem { public string Room { get; set; } = ""; public int Hours { get; set; } public double UtilizationPct { get; set; } }
public class InstructorLoadItem { public string Instructor { get; set; } = ""; public int Hours { get; set; } }

public interface IDashboardService { Task<DashboardSummary> GetSummaryAsync(); }
public interface IDashboardReportService { Task<OperationsDashboardViewModel> GetAsync(); }

// ============== College / Department / Program / Course / Instructor / Group reports ==============
public class EntityReportRow
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
    public string ParentEn { get; set; } = "";
    public string ParentAr { get; set; } = "";
    public string SubParentEn { get; set; } = "";
    public int DepartmentsCount { get; set; }
    public int ProgramsCount { get; set; }
    public int CoursesCount { get; set; }
    public int InstructorsCount { get; set; }
    public int GroupsCount { get; set; }
    public int RequiredSessions { get; set; }
    public int ScheduledSessions { get; set; }
    public int UnscheduledSessions { get; set; }
    public int CompletionPct { get; set; }
    public int ConflictsCount { get; set; }
    public int IssuesCount { get; set; }
    public string Status { get; set; } = "Ready";
    public bool IsActive { get; set; } = true;
    public bool CanDelete { get; set; } = true;
    public List<string> Issues { get; set; } = new();
    public Dictionary<string, string> Extras { get; set; } = new();
}

public class EntityReportSummary
{
    public int Total { get; set; }
    public int Active { get; set; }
    public int WithIssues { get; set; }
    public int AvgCompletion { get; set; }
    public List<EntityReportRow> Rows { get; set; } = new();
    public Dictionary<string, int> Extras { get; set; } = new();
}

public interface ICollegeReportService { Task<EntityReportSummary> GetReportAsync(); Task<EntityReportRow?> GetByIdAsync(int id); }
public interface IDepartmentReportService { Task<EntityReportSummary> GetReportAsync(); Task<EntityReportRow?> GetByIdAsync(int id); }
public interface IProgramReportService { Task<EntityReportSummary> GetReportAsync(); Task<EntityReportRow?> GetByIdAsync(int id); }
public interface ICourseReportService { Task<EntityReportSummary> GetReportAsync(); Task<EntityReportRow?> GetByIdAsync(int id); }
public interface IInstructorReportService { Task<EntityReportSummary> GetReportAsync(); Task<EntityReportRow?> GetByIdAsync(int id); }
public interface IStudentGroupEffectiveCountService
{
    Task<int> GetEffectiveStudentCountAsync(int groupId, int? timetableId);
    Task<Domain.Entities.TimetableGroupSnapshot?> GetEffectiveGroupInfoAsync(int groupId, int timetableId);
    Task<Domain.Entities.TimetableGroupSnapshot> CreateSnapshotForGenerationAsync(int groupId, int timetableId);
}

public interface IStudentGroupReportService { Task<EntityReportSummary> GetReportAsync(); Task<EntityReportRow?> GetByIdAsync(int id); }

// ============== Semester (existing) ==============
public class SemesterReport
{
    public int Id { get; set; }
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
    public string AcademicYear { get; set; } = "";
    public string Type { get; set; } = "";
    public string Status { get; set; } = "";
    public bool IsCurrent { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int DurationDays { get; set; }
    public int CoursesCount { get; set; }
    public int GroupsCount { get; set; }
    public int TimetablesCount { get; set; }
    public int RequiredSessions { get; set; }
    public int ScheduledSessions { get; set; }
    public int CompletionPct { get; set; }
    public int ConflictsCount { get; set; }
    public List<string> Issues { get; set; } = new();
}

public interface ISemesterReportService
{
    Task<List<SemesterReport>> GetAllAsync();
    Task<SemesterReport?> GetByIdAsync(int id);
    Task SetCurrentAsync(int id);
}

// ============== Room (existing, expanded) ==============
public class RoomReport
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Building { get; set; } = "";
    public int? BuildingId { get; set; }
    public int Floor { get; set; }
    public int Capacity { get; set; }
    public string Type { get; set; } = "";
    public string Status { get; set; } = "Ready";
    public double UtilizationPct { get; set; }
    public double OccupancyPct { get; set; }
    public int ScheduledSessions { get; set; }
    public bool HasProjector { get; set; }
    public bool HasComputers { get; set; }
    public bool HasWhiteboard { get; set; }
    public bool IsActive { get; set; }
    public string? Notes { get; set; }
    public List<string> Issues { get; set; } = new();
}

public class RoomReportSummary
{
    public int TotalRooms { get; set; }
    public int ReadyRooms { get; set; }
    public int InactiveRooms { get; set; }
    public int MissingDataRooms { get; set; }
    public int HasConflictsRooms { get; set; }
    public int DraftGeneratedOverlapRooms { get; set; }
    public int UnusedRooms { get; set; }
    public int OverusedRooms { get; set; }
    public double UtilizationRate { get; set; }
    public List<RoomReport> Rooms { get; set; } = new();
}

public interface IRoomReportService
{
    Task<RoomReportSummary> GetReportAsync(int? semesterId = null, string? utilizationScope = null, int? selectedTimetableId = null);
    Task<List<DTOs.Rooms.RoomConflictDetailDto>> GetRoomConflictsAsync(int roomId, int? semesterId = null, string? utilizationScope = null, int? selectedTimetableId = null);
}
