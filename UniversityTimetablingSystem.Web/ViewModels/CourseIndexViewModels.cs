using System;
using System.Collections.Generic;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class CourseIndexFilterVm
{
    public string? Search { get; set; }
    public int? ProgramId { get; set; }
    public int? StudyYear { get; set; }
    public int? SemesterId { get; set; }
    public CourseType? CourseType { get; set; }
    public int? InstructorId { get; set; }
    public string? InstructorRole { get; set; } // "Theory", "Practical"
    public int? GroupId { get; set; }
    public RoomType? RoomType { get; set; }
    public string? ActiveStatus { get; set; } // "Active", "Inactive"
    public string? LinkedGroupsStatus { get; set; } // "HasGroups", "MissingGroups"
    public string? InstructorAssignmentStatus { get; set; } // "MissingTheory", "MissingPractical"
    public string? ScopeSource { get; set; } // "Official", "Legacy"
    public string? IssueFilter { get; set; } // "WithIssues", "Ready"

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }
    public int TotalPages => TotalCount == 0 ? 1 : (int)Math.Ceiling((double)TotalCount / PageSize);

    public string? SortBy { get; set; }
    public string? SortDirection { get; set; } // "asc", "desc"

    public List<CourseIndexItemVm> Results { get; set; } = new();
}

public class CourseIndexItemVm
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    
    public int LectureHours { get; set; }
    public int TutorialHours { get; set; }
    public int PracticalHours { get; set; }
    public int TheorySessions { get; set; }
    public int PracticalSessions { get; set; }

    public CourseType CourseType { get; set; }
    public RoomType? TheoryRoomType { get; set; }
    public RoomType? PracticalRoomType { get; set; }
    
    public bool IsActive { get; set; }
    public bool CanDelete { get; set; }
    public int UnscheduledSessions { get; set; }

    public int GroupsCount { get; set; }
    public string ProgramsSummary { get; set; } = string.Empty;
    
    // For Match Summary UI
    public List<string> MatchSummaries { get; set; } = new();

    // Readiness and Issues
    public List<string> Issues { get; set; } = new();
    public string Status { get; set; } = string.Empty; // "Ready", "Needs Data", "Inactive"
    public bool HasConflicts { get; set; }

    // JSON properties for the View to parse or use
    public string InstructorsJson { get; set; } = "[]";
}

// Intermediate projection DTO to keep EF Core queries completely translatable
public class CourseIndexProjectionDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public int LectureHours { get; set; }
    public int TutorialHours { get; set; }
    public int LabHours { get; set; }
    public int SessionsPerWeek { get; set; }
    public int LabSessionsPerWeek { get; set; }
    public int SessionDurationMinutes { get; set; }
    public RoomType? RequiredRoomType { get; set; }
    public RoomType? PracticalRoomType { get; set; }
    public bool IsActive { get; set; }
    public CourseType Type { get; set; }
    public int? AssignedInstructorId { get; set; }

    public IEnumerable<CourseIndexProgramDto> Programs { get; set; } = new List<CourseIndexProgramDto>();
    public IEnumerable<CourseIndexPlanItemDto> PlanItems { get; set; } = new List<CourseIndexPlanItemDto>();
    public IEnumerable<CourseIndexGroupDto> Groups { get; set; } = new List<CourseIndexGroupDto>();
    public IEnumerable<CourseIndexInstructorDto> Instructors { get; set; } = new List<CourseIndexInstructorDto>();
    
    public int ScheduledEntriesCount { get; set; }
    public int ConflictsCount { get; set; }
}

public class CourseIndexProgramDto
{
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
}

public class CourseIndexPlanItemDto
{
    public string ProgramName { get; set; } = string.Empty;
    public int StudyYear { get; set; }
    public string SemesterName { get; set; } = string.Empty;
}

public class CourseIndexGroupDto
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int Section { get; set; }
    public string ProgramName { get; set; } = string.Empty;
}

public class CourseIndexInstructorDto
{
    public int InstructorId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public InstructorSessionType SessionType { get; set; }
    public bool IsActive { get; set; }
}
