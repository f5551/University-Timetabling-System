using System;

namespace UniversityTimetablingSystem.Domain.Entities;

public class ProgramCoursePlanItem
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int ProgramId { get; set; }
    public Program? Program { get; set; }
    public int StudyYear { get; set; }
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    
    // Per-Program Load Config
    public int? LectureHours { get; set; }
    public int? TutorialHours { get; set; }
    public int? LabHours { get; set; }
    public int? SessionsPerWeek { get; set; }
    public int? LabSessionsPerWeek { get; set; }
    public int? SessionDurationMinutes { get; set; }
    public UniversityTimetablingSystem.Domain.Enums.RoomType? RequiredRoomType { get; set; }
    public UniversityTimetablingSystem.Domain.Enums.RoomType? PracticalRoomType { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Helper methods to get effective values
    public int EffectiveLectureHours => LectureHours ?? Course?.LectureHours ?? 0;
    public int EffectiveTutorialHours => TutorialHours ?? Course?.TutorialHours ?? 0;
    public int EffectiveLabHours => LabHours ?? Course?.LabHours ?? 0;
    public int EffectiveSessionsPerWeek => SessionsPerWeek ?? Course?.SessionsPerWeek ?? 1;
    public int EffectiveLabSessionsPerWeek => LabSessionsPerWeek ?? Course?.LabSessionsPerWeek ?? 0;
    public int EffectiveSessionDurationMinutes => SessionDurationMinutes ?? Course?.SessionDurationMinutes ?? 90;
    public UniversityTimetablingSystem.Domain.Enums.RoomType? EffectiveRequiredRoomType => RequiredRoomType ?? Course?.RequiredRoomType;
    public UniversityTimetablingSystem.Domain.Enums.RoomType? EffectivePracticalRoomType => PracticalRoomType ?? Course?.PracticalRoomType;
}
