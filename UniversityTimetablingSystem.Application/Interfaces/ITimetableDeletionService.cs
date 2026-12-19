using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Application.Interfaces;

public class TimetableDeletionSummary
{
    public int ScheduleEntriesCount { get; set; }
    public int UnscheduledSessionsCount { get; set; }
    public int ApprovalRecordsCount { get; set; }
    public int NotificationsCount { get; set; }
    public int ConflictsCount { get; set; }
    public int LabSubgroupsCount { get; set; }
    public int GenerationRunsCount { get; set; }
    public int ActivityLogsCount { get; set; }
}

public interface ITimetableDeletionService
{
    Task<TimetableDeletionSummary> GetDeletionSummaryAsync(int timetableId);
    Task<bool> DeleteTimetablePermanentlyAsync(int timetableId, string currentUserId);
}
