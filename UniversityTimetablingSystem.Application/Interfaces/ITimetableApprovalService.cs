using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Application.Interfaces;

/// <summary>
/// Service skeleton for Timetable Approval Workflow (Phase 1).
/// Full implementation to be added in Phase 2/3.
/// </summary>
public interface ITimetableApprovalService
{
    Task<TimetableApprovalRequest?> GetActiveRequestAsync(int timetableId);
    Task<TimetableApprovalRequest> SubmitForApprovalAsync(int timetableId, int submittedByUserId);
    Task<List<TimetableApprovalDecision>> GetApprovalMatrixAsync(int timetableId);
    Task<TimetableApprovalRequest> ResubmitForApprovalAsync(int timetableId, int submittedByUserId);
    Task<List<TimetableApprovalRequest>> GetApprovalHistoryAsync(int timetableId);
    Task<TimetableApprovalRequest> PublishApprovedAsync(int timetableId, int publishedByUserId);
    
    Task<List<TimetableApprovalRequest>> GetReviewerQueueAsync(int userId);
    Task<TimetableApprovalDecision?> GetReviewerDecisionForTimetableAsync(int timetableId, int userId);
    Task ApproveAsync(int timetableId, int userId);
    Task RejectAsync(int timetableId, int userId, string comment);
    Task RepairApprovalWorkflowAsync(int timetableId);
}
