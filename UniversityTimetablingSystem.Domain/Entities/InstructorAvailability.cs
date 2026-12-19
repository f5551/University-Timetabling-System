using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class InstructorAvailability
{
    public int Id { get; set; }
    public int InstructorId { get; set; }
    public Instructor? Instructor { get; set; }
    public DayOfWeekEnum Day { get; set; }
    public int TimeSlotId { get; set; }
    public TimeSlot? TimeSlot { get; set; }
    public bool IsAvailable { get; set; } = true;
}
