using System.Collections.Generic;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class CourseLoadPreviewResponse
{
    public int TotalCourses { get; set; }
    public int TheoryCourses { get; set; }
    public int PracticalCourses { get; set; }
    
    public int TotalExpectedSessions { get; set; }
    public int TheorySessions { get; set; }
    public int PracticalSessions { get; set; }
    
    public int TotalGroups { get; set; }
    public int ExpectedLabSubgroups { get; set; }

    public List<CoursePreviewItem> Courses { get; set; } = new();

    // Debug Trace Additions
    public int RequestProgramId { get; set; }
    public int RequestStudyYear { get; set; }
    public int RequestSemesterId { get; set; }
    public List<int> RequestSelectedGroupIds { get; set; } = new();
    public List<CourseScopeTraceItemDto> ScopeTrace { get; set; } = new();
}

public class CourseScopeTraceItemDto
{
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string Source { get; set; } = "";
    public bool ProgramMatch { get; set; }
    public bool YearMatch { get; set; }
    public bool SemesterMatch { get; set; }
    public bool Active { get; set; }
    public bool Included { get; set; }
    public string Reason { get; set; } = "";
    public int EffectiveGroupCount { get; set; }
    public List<int> EffectiveGroupIds { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public class CoursePreviewItem
{
    public int CourseId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty; // Theory, Practical, Both
    public string Hours { get; set; } = string.Empty; // L / T / P
    
    public int TheoryHours { get; set; }
    public int PracticalHours { get; set; }
    
    public int ExpectedTheorySessions { get; set; }
    public int ExpectedPracticalSessions { get; set; }
    
    public string? TheoryRoomType { get; set; }
    public string? PracticalRoomType { get; set; }
    
    public int TheoryInstructorsCount { get; set; }
    public int PracticalInstructorsCount { get; set; }
    public int LinkedGroupsCount { get; set; }
    
    public List<string> Warnings { get; set; } = new();
    public string Status { get; set; } = "Ready";
}