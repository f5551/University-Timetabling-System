using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class TimetableApprovalRequest
{
    public int Id { get; set; }
    public int TimetableId { get; set; }
    public int SubmissionNumber { get; set; }
    public int SubmittedByUserId { get; set; }
    public DateTime SubmittedAt { get; set; }
    public ApprovalRequestStatus Status { get; set; } = ApprovalRequestStatus.Pending;
    
    [MaxLength(1000)]
    public string? Notes { get; set; }
    
    public bool IsActive { get; set; } = true;
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Timetable? Timetable { get; set; }
    public User? SubmittedByUser { get; set; }
    public ICollection<TimetableApprovalDecision> Decisions { get; set; } = new List<TimetableApprovalDecision>();
}
