using System;
using System.Collections.Generic;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class ActivityLogViewModel
{
    public int Id { get; set; }
    public string? Username { get; set; }
    public string? UserRole { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? EntityName { get; set; }
    public int? EntityId { get; set; }
    public string? EntityDisplayName { get; set; }
    public string? Description { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ActivityLogFilterViewModel
{
    public string? SearchTerm { get; set; }
    public string? Username { get; set; }
    public string? Category { get; set; }
    public string? ActionType { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string? EntityName { get; set; }
    
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int TotalPages { get; set; }
    public int TotalRecords { get; set; }
    
    public List<ActivityLogViewModel> Logs { get; set; } = new();
    
    public List<string> Categories { get; set; } = new();
    public List<string> ActionTypes { get; set; } = new();
    public List<string> Entities { get; set; } = new();
}
