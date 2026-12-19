using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class TimetableApprovalDecision
{
    public int Id { get; set; }
    public int ApprovalRequestId { get; set; }
    public int TimetableId { get; set; }
    public ApprovalRoleKey RequiredRoleKey { get; set; }
    
    [MaxLength(100)]
    public string RequiredRoleName { get; set; } = string.Empty;
    
    public ApprovalDecisionStatus Decision { get; set; } = ApprovalDecisionStatus.Pending;
    public int? ApproverUserId { get; set; }
    
    [MaxLength(1000)]
    public string? Comment { get; set; }
    
    public DateTime? DecidedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    [NotMapped]
    public int StepOrder => GetApprovalStepOrder(RequiredRoleKey);

    [NotMapped]
    public bool IsCurrent => Decision == ApprovalDecisionStatus.Pending;

    public static int GetApprovalStepOrder(ApprovalRoleKey role)
    {
        return role switch
        {
            ApprovalRoleKey.HeadOfDepartment => 1,
            ApprovalRoleKey.QualityOfficer => 2,
            ApprovalRoleKey.DeanOfFaculty => 3,
            _ => 99
        };
    }

    public TimetableApprovalRequest? ApprovalRequest { get; set; }
    public Timetable? Timetable { get; set; }
    public User? ApproverUser { get; set; }
}
