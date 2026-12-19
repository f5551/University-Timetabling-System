using System;
using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class RoomReservation
{
    public int Id { get; set; }
    
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    
    public DateTime ReservationDate { get; set; }
    
    public DayOfWeek DayOfWeek { get; set; }
    
    public int TimeSlotId { get; set; }
    public TimeSlot? TimeSlot { get; set; }
    
    public ReservationReason Reason { get; set; }
    
    [MaxLength(500)]
    public string? Notes { get; set; }
    
    [Required]
    [MaxLength(450)]
    public string ReservedByUserId { get; set; } = string.Empty;
    
    [MaxLength(256)]
    public string? ReservedByUserName { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    
    public bool IsCancelled { get; set; }
    public DateTime? CancelledAt { get; set; }
    
    [MaxLength(450)]
    public string? CancelledByUserId { get; set; }
    
    [MaxLength(500)]
    public string? CancellationReason { get; set; }
}
