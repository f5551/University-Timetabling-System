using System;
using System.Collections.Generic;

namespace UniversityTimetablingSystem.Domain.Entities;

public class GenerationRun
{
    public int Id { get; set; }
    public int TimetableId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? TriggeredByUserId { get; set; }
    public string? TriggeredByUsername { get; set; }
    public string? GenerationBehavior { get; set; }
    public string Status { get; set; } = "Running";
    public int TotalRequiredSessions { get; set; } = 0;
    public int TotalScheduledSessions { get; set; } = 0;
    public int TotalUnscheduledSessions { get; set; } = 0;
    public string? Notes { get; set; }

    public Timetable Timetable { get; set; } = null!;
    public ICollection<UnscheduledSession> UnscheduledSessions { get; set; } = new List<UnscheduledSession>();
}
