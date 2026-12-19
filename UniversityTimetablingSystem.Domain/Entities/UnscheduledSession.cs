using System;

namespace UniversityTimetablingSystem.Domain.Entities;

public class UnscheduledSession
{
    public int Id { get; set; }
    public int GenerationRunId { get; set; }
    public int TimetableId { get; set; }
    
    public int? CourseId { get; set; }
    public string? CourseCode { get; set; }
    public string? CourseName { get; set; }
    
    public int? StudentGroupId { get; set; }
    public string? StudentGroupCode { get; set; }
    public string? StudentGroupName { get; set; }
    
    public int? InstructorId { get; set; }
    public string? InstructorName { get; set; }
    
    public int? TimetableLabSubgroupId { get; set; }
    public string? TimetableLabSubgroupName { get; set; }
    
    public string SessionType { get; set; } = "Theory"; // Theory, Practical, Unknown
    public int? SessionIndex { get; set; }
    public string? RequiredRoomType { get; set; }
    
    public string FailureReasonCode { get; set; } = "Unknown";
    public string FailureReasonTitle { get; set; } = string.Empty;
    public string? FailureReasonDetails { get; set; }
    
    public int TriedDaysCount { get; set; } = 0;
    public int TriedTimeSlotsCount { get; set; } = 0;
    public int TriedRoomsCount { get; set; } = 0;
    public int TriedInstructorsCount { get; set; } = 0;
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public GenerationRun GenerationRun { get; set; } = null!;
    public Timetable Timetable { get; set; } = null!;
}
