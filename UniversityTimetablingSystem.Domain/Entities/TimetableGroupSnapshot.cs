using System;
using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class TimetableGroupSnapshot
{
    public int Id { get; set; }
    
    [Required]
    public int TimetableId { get; set; }
    public Timetable Timetable { get; set; } = null!;

    [Required]
    public int StudentGroupId { get; set; }
    public Group StudentGroup { get; set; } = null!;

    public int? ProgramId { get; set; }
    public Program? Program { get; set; }

    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }

    public int StudyYear { get; set; }
    public int Section { get; set; }

    [MaxLength(20)]
    public string GroupCode { get; set; } = string.Empty;

    [MaxLength(100)]
    public string GroupName { get; set; } = string.Empty;

    [Required]
    public int StudentCountAtGeneration { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

