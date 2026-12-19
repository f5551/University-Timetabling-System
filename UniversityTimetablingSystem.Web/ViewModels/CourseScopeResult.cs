namespace UniversityTimetablingSystem.Web.ViewModels;

using System.Collections.Generic;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;

public class CourseScopeResult
{
    public List<CourseOffering> CourseOfferings { get; set; } = new List<CourseOffering>();
    public List<int> CourseIds { get; set; } = new List<int>();
    
    public int TotalOfficialPlanItems { get; set; }
    public int TotalStrictLegacyItems { get; set; }
    public List<int> SelectedGroupIds { get; set; } = new List<int>();
    
    public List<CourseScopeTraceItem> TraceItems { get; set; } = new List<CourseScopeTraceItem>();
    
    // Detailed breakdown: CourseId -> Source ("ProgramCoursePlanItems" or "Strict Legacy Fallback")
    public Dictionary<int, string> CourseSources { get; set; } = new Dictionary<int, string>();
    public Dictionary<int, List<int>> EffectiveGroupsByCourse { get; set; } = new Dictionary<int, List<int>>();
    
    public string DebugSummary { get; set; } = string.Empty;
}

public class CourseScopeTraceItem
{
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    
    public bool ProgramMatch { get; set; }
    public bool YearMatch { get; set; }
    public bool SemesterMatch { get; set; }
    public bool Active { get; set; }
    
    public bool Included { get; set; }
    public string Reason { get; set; } = string.Empty;
    public List<int> EffectiveGroupIds { get; set; } = new List<int>();
    public int EffectiveGroupCount { get; set; }
    public List<string> Warnings { get; set; } = new List<string>();
}
