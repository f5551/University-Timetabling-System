using System;
using System.Collections.Generic;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Web.ViewModels.Rooms;

public class RoomAvailabilityFilterVm
{
    public DateTime Date { get; set; } = DateTime.Today;
    public int? TimetableId { get; set; }
    public int? BuildingId { get; set; }
    public int? Floor { get; set; }
    public RoomType? RoomType { get; set; }
    public int? MinCapacity { get; set; }
}

public class RoomAvailabilityGridVm
{
    public RoomAvailabilityFilterVm Filter { get; set; } = new();
    public DateTime Date { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    
    // Summary
    public int TotalRooms { get; set; }
    public int AvailableSlots { get; set; }
    public int AcademicBusySlots { get; set; }
    public int ReservedSlots { get; set; }
    public double UtilizationPercentage { get; set; }
    
    // Matrix: List of Rooms, each with a List of Cells
    public List<RoomAvailabilityRowVm> Rows { get; set; } = new();
    public List<TimeSlotHeaderVm> TimeSlots { get; set; } = new();
}

public class TimeSlotHeaderVm
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
}

public class RoomAvailabilityRowVm
{
    public int RoomId { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string RoomType { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    
    public List<RoomAvailabilityCellVm> Cells { get; set; } = new();
}

public enum RoomCellState
{
    Available,
    AcademicBusy,
    Reserved,
    Inactive
}

public class RoomAvailabilityCellVm
{
    public int TimeSlotId { get; set; }
    public RoomCellState State { get; set; }
    
    // Academic details
    public string? CourseCode { get; set; }
    public string? GroupName { get; set; }
    public string? InstructorName { get; set; }
    public string? TimetableName { get; set; }
    
    // Reservation details
    public int? ReservationId { get; set; }
    public ReservationReason? Reason { get; set; }
    public string? ReservedByUserName { get; set; }
}

public class CreateReservationVm
{
    public int RoomId { get; set; }
    public DateTime ReservationDate { get; set; }
    public int TimeSlotId { get; set; }
    public ReservationReason Reason { get; set; }
    public string? Notes { get; set; }
    public int RepeatCount { get; set; } = 1;
    public int? TimetableId { get; set; }
}

public class ReservationSlotDto
{
    public int RoomId { get; set; }
    public DateTime Date { get; set; }
    public int TimeSlotId { get; set; }
    
    // UI mapping info
    public string? RoomCode { get; set; }
    public string? RoomType { get; set; }
    public int? Capacity { get; set; }
    public string? TimeSlotName { get; set; }
    public string? SuggestionReason { get; set; }
}

public class PreviewRecurringRequestVm : CreateReservationVm
{
}

public class PreviewRecurringResponseVm
{
    public bool Success { get; set; }
    public bool RequiresAlternatives { get; set; }
    
    public List<ReservationSlotDto> OriginalPlan { get; set; } = new();
    public List<string> Conflicts { get; set; } = new();
    public List<ReservationSlotDto> SuggestedPlan { get; set; } = new();
    public List<string> FailureReasons { get; set; } = new();
}

public class ApplyRecurringRequestVm
{
    public List<ReservationSlotDto> Plan { get; set; } = new();
    public ReservationReason Reason { get; set; }
    public string? Notes { get; set; }
}

public class ReservationDetailsVm
{
    public int Id { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public DateTime ReservationDate { get; set; }
    public string TimeSlotName { get; set; } = string.Empty;
    public string ReasonText { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? ReservedByUserName { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsCancelled { get; set; }
    public string? CancellationReason { get; set; }
    
    public string BuildingName { get; set; } = string.Empty;
    public int Floor { get; set; }
    public string Day { get; set; } = string.Empty;
    public ReservationReason Reason { get; set; }
}

public class UpdateReservationDto
{
    public ReservationReason Reason { get; set; }
    public string? Notes { get; set; }
}

public class ReservationListItemVm
{
    public int Id { get; set; }
    public string RoomCode { get; set; } = string.Empty;
    public DateTime ReservationDate { get; set; }
    public string TimeSlotName { get; set; } = string.Empty;
    public ReservationReason Reason { get; set; }
    public string ReasonText { get; set; } = string.Empty;
    public string ReservedByUserName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsCancelled { get; set; }
}
