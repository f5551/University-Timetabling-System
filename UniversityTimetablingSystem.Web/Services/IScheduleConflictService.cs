using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Services;

public interface IScheduleConflictService
{
    Task<ScheduleConflictSummaryVm> RecalculateTimetableConflictsAsync(int timetableId);
    Task<List<ScheduleConflict>> GetConflictsByTimetableAsync(int timetableId);
    Task<List<TimetableConflictListVm>> GetTimetablesWithConflictsAsync();
    Task MarkConflictResolvedAsync(int conflictId, string resolutionNote, int resolvedByUserId);
    Task MarkConflictIgnoredAsync(int conflictId, string note, int resolvedByUserId);
    Task ReopenConflictAsync(int conflictId);
    Task<ScheduleConflictSummaryVm> GetConflictSummaryAsync(int timetableId);
}
