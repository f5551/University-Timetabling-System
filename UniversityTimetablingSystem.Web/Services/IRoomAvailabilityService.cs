using System.Threading.Tasks;
using UniversityTimetablingSystem.Web.ViewModels.Rooms;

namespace UniversityTimetablingSystem.Web.Services.Interfaces;

public interface IRoomAvailabilityService
{
    Task<RoomAvailabilityGridVm> GetAvailabilityGridAsync(RoomAvailabilityFilterVm filter);
    Task<(bool Success, string Message, int? ReservationId)> CreateSingleReservationAsync(CreateReservationVm model, string userId, string userName);
    Task<(bool Success, string Message)> CancelReservationAsync(int id, string userId, string reason);
    Task<ReservationDetailsVm?> GetReservationDetailsAsync(int id);
    Task<PreviewRecurringResponseVm> PreviewRecurringAsync(PreviewRecurringRequestVm request);
    Task<(bool Success, string Message)> ApplyRecurringAsync(ApplyRecurringRequestVm request, string userId, string userName);
    Task<(bool Success, string Message)> UpdateReservationAsync(int id, UpdateReservationDto dto, string userId);
    Task<System.Collections.Generic.List<ReservationListItemVm>> GetReservationsForDateAsync(System.DateTime date);
    Task<RoomDetailsPanelVm> GetRoomDetailsPanelAsync(int roomId, string utilizationScope, System.DateTime selectedDate, int? semesterId = null, int? selectedTimetableId = null);
}
