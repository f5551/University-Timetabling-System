using System.Threading.Tasks;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Services;

public interface ITimetableIntegrityScannerService
{
    Task<TimetableIndexHealthSummaryVm> GetIndexHealthSummaryAsync(TimetableIndexFilterVm filter);
    Task<TimetableIntegrityScanResultVm> ScanVisibleTimetablesAsync(TimetableIndexFilterVm filter);
    Task<List<int>> GetTimetableIdsToScanAsync(TimetableIndexFilterVm filter, bool forceFullRescan = false);
    Task<TimetableIntegrityScanResultVm> ScanTimetableAsync(int timetableId);
    Task<TimetableIntegrityScanResultVm> GetTimetableHealthDetailsAsync(int timetableId);
    Task MarkTimetableHealthStaleAsync(int timetableId, string reason);
    Task RecalculateAfterTimetableMutationAsync(int timetableId, string operation);
}
