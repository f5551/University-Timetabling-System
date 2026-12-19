using System;
using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Domain.Entities;

public class SystemSetting
{
    [Key]
    public string Key { get; set; } = default!;
    
    public string? Value { get; set; }
    
    public string? DataType { get; set; }
    
    public string? SettingGroup { get; set; }
    
    public string? Description { get; set; }
    
    public bool IsSensitive { get; set; }
    
    public DateTime UpdatedAtUtc { get; set; }
    
    public int? UpdatedByUserId { get; set; }
}
