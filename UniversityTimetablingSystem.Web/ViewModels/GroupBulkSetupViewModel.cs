using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class BulkGroupSetupRequest
{
    [Required]
    public int ProgramId { get; set; }
    
    [Required]
    public int SemesterId { get; set; }

    public int MaxStudyYear { get; set; } = 4;
    public int NumberOfSections { get; set; } = 2; // e.g. 2 means A and B
    
    public bool AutoGenerateCode { get; set; } = true;
    public bool AutoGenerateName { get; set; } = true;
    public bool MarkAllActive { get; set; } = true;

    // Structure: Year -> Section -> StudentsCount
    public List<BulkGroupYearItem> Years { get; set; } = new();
}

public class BulkGroupYearItem
{
    public int StudyYear { get; set; }
    public List<BulkGroupSectionItem> Sections { get; set; } = new();
}

public class BulkGroupSectionItem
{
    public int Section { get; set; }
    public int StudentsCount { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? ActionStatus { get; set; }
    public bool IsLocked { get; set; }
}
