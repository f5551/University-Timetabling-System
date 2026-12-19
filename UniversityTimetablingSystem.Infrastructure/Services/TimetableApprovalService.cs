using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

using Microsoft.Extensions.Logging;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class TimetableApprovalService : ITimetableApprovalService
{
    private readonly AppDbContext _db;
    private readonly IActivityLogService _activityLogService;
    private readonly INotificationService _notificationService;
    private readonly ITimetableActivityService _actSvc;
    private readonly ILogger<TimetableApprovalService> _logger;

    public TimetableApprovalService(
        AppDbContext db, 
        IActivityLogService activityLogService, 
        INotificationService notificationService, 
        ITimetableActivityService actSvc,
        ILogger<TimetableApprovalService> logger)
    {
        _db = db;
        _activityLogService = activityLogService;
        _notificationService = notificationService;
        _actSvc = actSvc;
        _logger = logger;
    }

    public async Task<TimetableApprovalRequest?> GetActiveRequestAsync(int timetableId)
    {
        var activeRequests = await _db.TimetableApprovalRequests
            .Include(r => r.Decisions)
            .Where(r => r.TimetableId == timetableId && r.IsActive)
            .OrderByDescending(r => r.SubmissionNumber)
            .ToListAsync();

        if (activeRequests.Count > 1)
        {
            _logger.LogWarning("Timetable {TimetableId} has {Count} active approval requests. Returning the one with highest SubmissionNumber.", timetableId, activeRequests.Count);
        }

        return activeRequests.FirstOrDefault();
    }

    public async Task<List<TimetableApprovalDecision>> GetApprovalMatrixAsync(int timetableId)
    {
        var activeRequest = await GetActiveRequestAsync(timetableId);
        if (activeRequest == null) return new List<TimetableApprovalDecision>();

        return activeRequest.Decisions.ToList();
    }

    public async Task<TimetableApprovalRequest> SubmitForApprovalAsync(int timetableId, int submittedByUserId)
    {
        // Find Timetable
        var timetable = await _db.Timetables
            .Include(t => t.Entries)
            .FirstOrDefaultAsync(t => t.Id == timetableId);

        if (timetable == null)
            throw new Exception("Timetable not found.");

        if (!timetable.Entries.Any())
            throw new Exception("Cannot submit an empty timetable for approval.");

        if (timetable.Status == TimetableStatus.Published || timetable.Status == TimetableStatus.Archived)
            throw new Exception("Cannot submit a Published or Archived timetable.");

        var hasCriticalConflicts = await _db.ScheduleConflicts
            .AnyAsync(c => c.TimetableId == timetableId && c.Severity == "Critical" && c.Status == "Pending");
        if (hasCriticalConflicts)
            throw new Exception("Cannot submit timetable. Please resolve all Critical Conflicts first.");

        var hasUnscheduled = await _db.UnscheduledSessions
            .AnyAsync(u => u.TimetableId == timetableId);
        if (hasUnscheduled)
            throw new Exception("Cannot submit timetable. Please schedule all remaining sessions first.");

        var activeRequest = await GetActiveRequestAsync(timetableId);
        if (activeRequest != null)
            throw new Exception("This timetable already has an active approval request.");

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var nextSubmissionNumber = await _db.TimetableApprovalRequests
                .Where(r => r.TimetableId == timetableId)
                .MaxAsync(r => (int?)r.SubmissionNumber) ?? 0;
            nextSubmissionNumber++;

            var request = new TimetableApprovalRequest
            {
                TimetableId = timetableId,
                SubmissionNumber = nextSubmissionNumber,
                SubmittedByUserId = submittedByUserId,
                SubmittedAt = DateTime.UtcNow,
                Status = ApprovalRequestStatus.Pending,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.TimetableApprovalRequests.Add(request);
            await _db.SaveChangesAsync();

            var decisions = new List<TimetableApprovalDecision>
            {
                new TimetableApprovalDecision
                {
                    ApprovalRequestId = request.Id,
                    TimetableId = timetableId,
                    RequiredRoleKey = ApprovalRoleKey.HeadOfDepartment,
                    RequiredRoleName = "Head of Department",
                    Decision = ApprovalDecisionStatus.Pending, // 1st Step is Pending
                    CreatedAt = DateTime.UtcNow
                },
                new TimetableApprovalDecision
                {
                    ApprovalRequestId = request.Id,
                    TimetableId = timetableId,
                    RequiredRoleKey = ApprovalRoleKey.QualityOfficer,
                    RequiredRoleName = "Quality Officer",
                    Decision = ApprovalDecisionStatus.Waiting, // 2nd Step is Waiting
                    CreatedAt = DateTime.UtcNow
                },
                new TimetableApprovalDecision
                {
                    ApprovalRequestId = request.Id,
                    TimetableId = timetableId,
                    RequiredRoleKey = ApprovalRoleKey.DeanOfFaculty,
                    RequiredRoleName = "Dean of the Faculty",
                    Decision = ApprovalDecisionStatus.Waiting, // 3rd Step is Waiting
                    CreatedAt = DateTime.UtcNow
                }
            };

            _db.TimetableApprovalDecisions.AddRange(decisions);

            timetable.Status = TimetableStatus.SubmittedForApproval;
            _db.Timetables.Update(timetable);

            await _db.SaveChangesAsync();

            try
            {
                await _activityLogService.LogTimetableActionAsync(
                    "Timetables.SubmitForApproval",
                    timetable.Name,
                    $"Submitted for approval, SubmissionNumber = {nextSubmissionNumber}");
                await _actSvc.LogAsync(timetableId, "SubmittedForApproval", "Submitted for approval", "Timetable was submitted for approval.");
            }
            catch { /* Ignore activity log errors */ }

            await transaction.CommitAsync();

            // Notify the first step ONLY (HeadOfDepartment) safely after commit
            try
            {
                await NotifyReviewersOfSubmissionAsync(request.Id, timetable.Name, ApprovalRoleKey.HeadOfDepartment);
            }
            catch { /* Ignore notification errors */ }

            return request;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<List<TimetableApprovalRequest>> GetApprovalHistoryAsync(int timetableId)
    {
        return await _db.TimetableApprovalRequests
            .Include(r => r.Decisions)
            .Include(r => r.SubmittedByUser)
            .Where(r => r.TimetableId == timetableId && !r.IsActive)
            .OrderByDescending(r => r.SubmissionNumber)
            .ToListAsync();
    }

    public async Task<TimetableApprovalRequest> ResubmitForApprovalAsync(int timetableId, int submittedByUserId)
    {
        var activeRequest = await GetActiveRequestAsync(timetableId);
        if (activeRequest == null)
            throw new Exception("No active approval request found.");

        var timetable = await _db.Timetables.FindAsync(timetableId);
        if (timetable == null)
            throw new Exception("Timetable not found.");

        if (timetable.Status == TimetableStatus.Published || timetable.Status == TimetableStatus.Archived)
            throw new Exception("Timetable is in an invalid state for resubmission.");

        var hasCriticalConflicts = await _db.ScheduleConflicts
            .AnyAsync(c => c.TimetableId == timetableId && c.Severity == "Critical" && c.Status == "Pending");
        if (hasCriticalConflicts)
            throw new Exception("Cannot resubmit timetable. Please resolve all Critical Conflicts first.");

        var hasUnscheduled = await _db.UnscheduledSessions
            .AnyAsync(u => u.TimetableId == timetableId);
        if (hasUnscheduled)
            throw new Exception("Cannot resubmit timetable. Please schedule all remaining sessions first.");

        bool hasRejected = activeRequest.Decisions.Any(d => d.Decision == ApprovalDecisionStatus.Rejected);
        if (!hasRejected && activeRequest.Status != ApprovalRequestStatus.NeedsRevision && timetable.Status != TimetableStatus.NeedsRevision)
            throw new Exception("Can only resubmit if there is a rejection or revision needed.");

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // Close old requests
            var activeRequests = await _db.TimetableApprovalRequests
                .Where(r => r.TimetableId == timetableId && r.IsActive)
                .ToListAsync();

            int maxSubmission = await _db.TimetableApprovalRequests
                .Where(r => r.TimetableId == timetableId)
                .Select(r => (int?)r.SubmissionNumber)
                .MaxAsync() ?? 0;
            
            foreach (var req in activeRequests)
            {
                req.IsActive = false;
                req.Status = ApprovalRequestStatus.NeedsRevision;
                req.CompletedAt = DateTime.UtcNow;
                req.UpdatedAt = DateTime.UtcNow;
                req.Notes = $"Superseded by resubmission #{maxSubmission + 1}";
                _db.TimetableApprovalRequests.Update(req);
            }
            if (activeRequests.Any())
                await _db.SaveChangesAsync();

            // Create new request
            var request = new TimetableApprovalRequest
            {
                TimetableId = timetableId,
                SubmissionNumber = maxSubmission + 1,
                SubmittedByUserId = submittedByUserId,
                SubmittedAt = DateTime.UtcNow,
                Status = ApprovalRequestStatus.Pending,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.TimetableApprovalRequests.Add(request);
            await _db.SaveChangesAsync();

            var decisions = new List<TimetableApprovalDecision>
            {
                new TimetableApprovalDecision
                {
                    ApprovalRequestId = request.Id,
                    TimetableId = timetableId,
                    RequiredRoleKey = ApprovalRoleKey.HeadOfDepartment,
                    RequiredRoleName = "Head of Department",
                    Decision = ApprovalDecisionStatus.Pending, // 1st Step is Pending
                    CreatedAt = DateTime.UtcNow
                },
                new TimetableApprovalDecision
                {
                    ApprovalRequestId = request.Id,
                    TimetableId = timetableId,
                    RequiredRoleKey = ApprovalRoleKey.QualityOfficer,
                    RequiredRoleName = "Quality Officer",
                    Decision = ApprovalDecisionStatus.Waiting, // 2nd Step is Waiting
                    CreatedAt = DateTime.UtcNow
                },
                new TimetableApprovalDecision
                {
                    ApprovalRequestId = request.Id,
                    TimetableId = timetableId,
                    RequiredRoleKey = ApprovalRoleKey.DeanOfFaculty,
                    RequiredRoleName = "Dean of the Faculty",
                    Decision = ApprovalDecisionStatus.Waiting, // 3rd Step is Waiting
                    CreatedAt = DateTime.UtcNow
                }
            };

            _db.TimetableApprovalDecisions.AddRange(decisions);

            timetable.Status = TimetableStatus.SubmittedForApproval;
            _db.Timetables.Update(timetable);

            await _db.SaveChangesAsync();

            try
            {
                await _activityLogService.LogTimetableActionAsync(
                    "Timetables.ResubmitForApproval",
                    timetable.Name,
                    $"Resubmitted for approval, old submission #{maxSubmission}, new submission #{request.SubmissionNumber}");
                await _actSvc.LogAsync(timetableId, "ResubmittedForApproval", "Resubmitted for approval", "Timetable was resubmitted for approval after revision.");
            }
            catch { /* Ignore activity log errors */ }

            await transaction.CommitAsync();

            // Notify the first step ONLY (HeadOfDepartment) safely after commit
            try
            {
                await NotifyReviewersOfSubmissionAsync(request.Id, timetable.Name, ApprovalRoleKey.HeadOfDepartment);
            }
            catch { /* Ignore notification errors */ }

            return request;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<TimetableApprovalRequest> PublishApprovedAsync(int timetableId, int publishedByUserId)
    {
        var activeRequest = await GetActiveRequestAsync(timetableId);
        if (activeRequest == null)
            throw new Exception("No active approval request found.");

        var timetable = await _db.Timetables.FindAsync(timetableId);
        if (timetable == null)
            throw new Exception("Timetable not found.");

        if (timetable.Status == TimetableStatus.Published || timetable.Status == TimetableStatus.Archived)
            throw new Exception("Timetable is already published or archived.");

        if (timetable.Status != TimetableStatus.Approved)
            throw new Exception("Timetable must be fully approved before publishing.");

        if (activeRequest.Status != ApprovalRequestStatus.Approved)
            throw new Exception("Approval request must be fully approved.");

        if (!activeRequest.Decisions.Any() || !activeRequest.Decisions.All(d => d.Decision == ApprovalDecisionStatus.Approved))
            throw new Exception("All decisions must be approved to publish.");

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            timetable.Status = TimetableStatus.Published;
            _db.Timetables.Update(timetable);
            await _db.SaveChangesAsync();

            try
            {
                await _activityLogService.LogTimetableActionAsync(
                    "Timetables.PublishApproved",
                    timetable.Name,
                    $"Published approved timetable, ApprovalRequestId = {activeRequest.Id}, SubmissionNumber = {activeRequest.SubmissionNumber}");
                await _actSvc.LogAsync(timetableId, "TimetablePublished", "Timetable published", "Timetable was published and is now active.");
            }
            catch { /* Ignore activity log errors */ }

            await transaction.CommitAsync();

            try
            {
                await _notificationService.CreateAsync(
                    userId: activeRequest.SubmittedByUserId,
                    title: "Timetable Published",
                    message: $"Timetable '{timetable.Name}' has been successfully published.",
                    type: "TimetablePublished",
                    entityType: "Timetable",
                    entityId: timetable.Id,
                    url: $"/Timetables/Details/{timetable.Id}",
                    priority: "Normal",
                    iconClass: "bi-send"
                );
            }
            catch { /* Ignore notification errors */ }

            return activeRequest;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private ApprovalRoleKey? ResolveApprovalRoleKeyForCurrentUser(UserRole role)
    {
        return role switch {
            UserRole.DeanOfFaculty => ApprovalRoleKey.DeanOfFaculty,
            UserRole.HeadOfDepartment => ApprovalRoleKey.HeadOfDepartment,
            UserRole.QualityOfficer => ApprovalRoleKey.QualityOfficer,
            _ => null
        };
    }

    public async Task<List<TimetableApprovalRequest>> GetReviewerQueueAsync(int userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return new List<TimetableApprovalRequest>();

        var roleKey = ResolveApprovalRoleKeyForCurrentUser(user.Role);
        if (roleKey == null) return new List<TimetableApprovalRequest>();

        var query = _db.TimetableApprovalRequests
            .Include(r => r.Timetable)
                .ThenInclude(t => t!.Program)
                    .ThenInclude(p => p!.Department)
            .Include(r => r.Timetable)
                .ThenInclude(t => t!.Semester)
            .Include(r => r.Decisions)
            .Where(r => r.IsActive && r.Decisions.Any(d => d.RequiredRoleKey == roleKey.Value && d.Decision == ApprovalDecisionStatus.Pending));

        // Apply scope filtering
        if (user.Role == UserRole.DeanOfFaculty && user.CollegeId.HasValue)
        {
            query = query.Where(r => r.Timetable!.Program != null && r.Timetable.Program.Department != null && r.Timetable.Program.Department.CollegeId == user.CollegeId.Value);
        }
        else if ((user.Role == UserRole.HeadOfDepartment || user.Role == UserRole.QualityOfficer || user.Role == UserRole.AcademicCoordinator) && user.DepartmentId.HasValue)
        {
            query = query.Where(r => r.Timetable!.Program != null && r.Timetable.Program.DepartmentId == user.DepartmentId.Value);
        }

        var requests = await query
            .OrderByDescending(r => r.SubmittedAt)
            .ToListAsync();

        return requests;
    }

    public async Task<TimetableApprovalDecision?> GetReviewerDecisionForTimetableAsync(int timetableId, int userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null) return null;

        var roleKey = ResolveApprovalRoleKeyForCurrentUser(user.Role);
        if (roleKey == null) return null;

        var activeRequest = await GetActiveRequestAsync(timetableId);
        if (activeRequest == null) return null;

        return activeRequest.Decisions.FirstOrDefault(d => d.RequiredRoleKey == roleKey.Value);
    }

    private static void ValidateReviewerScope(User user, Timetable timetable)
    {
        if (user.Role == UserRole.DeanOfFaculty && user.CollegeId.HasValue)
        {
            if (timetable.Program?.Department?.CollegeId != user.CollegeId.Value)
                throw new UnauthorizedAccessException("You are not authorized to review timetables outside your college.");
        }
        else if ((user.Role == UserRole.HeadOfDepartment || user.Role == UserRole.QualityOfficer || user.Role == UserRole.AcademicCoordinator) && user.DepartmentId.HasValue)
        {
            if (timetable.Program?.DepartmentId != user.DepartmentId.Value)
                throw new UnauthorizedAccessException("You are not authorized to review timetables outside your department.");
        }
    }

    public async Task ApproveAsync(int timetableId, int userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user == null || !user.IsActive) throw new Exception("User not found or inactive.");

        var roleKey = ResolveApprovalRoleKeyForCurrentUser(user.Role);
        if (roleKey == null) throw new Exception("User does not have a reviewer role.");

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var activeRequest = await GetActiveRequestAsync(timetableId);
            if (activeRequest == null) throw new Exception("No active approval request found.");

            var decision = activeRequest.Decisions.FirstOrDefault(d => d.RequiredRoleKey == roleKey.Value);
            if (decision == null) throw new Exception("No decision record found for your role.");

            if (decision.Decision == ApprovalDecisionStatus.Approved || decision.Decision == ApprovalDecisionStatus.Rejected)
                throw new ApplicationException("This approval step has already been processed.");
                
            if (decision.Decision != ApprovalDecisionStatus.Pending)
                throw new ApplicationException($"This timetable is not waiting for {decision.RequiredRoleName} approval yet.");

            var previousSteps = activeRequest.Decisions.Where(d => d.StepOrder < decision.StepOrder);
            if (previousSteps.Any(d => d.Decision != ApprovalDecisionStatus.Approved))
                throw new Exception("Previous approval steps have not been completed yet.");

            var timetable = await _db.Timetables
                .Include(t => t.Program)
                    .ThenInclude(p => p!.Department)
                .FirstOrDefaultAsync(t => t.Id == timetableId);
            if (timetable == null || timetable.Status == TimetableStatus.Published || timetable.Status == TimetableStatus.Archived)
                throw new Exception("Timetable is in an invalid state for approval.");

            ValidateReviewerScope(user, timetable);

            // 4. Mark current as Approved
            decision.Decision = ApprovalDecisionStatus.Approved;
            decision.ApproverUserId = userId;
            decision.DecidedAt = DateTime.UtcNow;
            decision.UpdatedAt = DateTime.UtcNow;

            _db.TimetableApprovalDecisions.Update(decision);

            // 5. Find next step
            var nextStep = activeRequest.Decisions
                .OrderBy(d => d.StepOrder)
                .FirstOrDefault(d => d.StepOrder > decision.StepOrder);

            if (nextStep != null)
            {
                nextStep.Decision = ApprovalDecisionStatus.Pending;
                nextStep.UpdatedAt = DateTime.UtcNow;
                _db.TimetableApprovalDecisions.Update(nextStep);
                
                timetable.Status = TimetableStatus.UnderReview;
                activeRequest.Status = ApprovalRequestStatus.InReview;
            }
            else
            {
                // 6. No next step, fully approved
                timetable.Status = TimetableStatus.Approved;
                activeRequest.Status = ApprovalRequestStatus.Approved;
                activeRequest.CompletedAt = DateTime.UtcNow;
            }

            _db.Timetables.Update(timetable);
            _db.TimetableApprovalRequests.Update(activeRequest);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            try
            {
                if (nextStep != null)
                {
                    await NotifyReviewersOfSubmissionAsync(activeRequest.Id, timetable.Name, nextStep.RequiredRoleKey);
                }
                else
                {
                    await _notificationService.CreateAsync(
                        userId: activeRequest.SubmittedByUserId,
                        title: "Timetable Fully Approved",
                        message: $"Timetable '{timetable.Name}' has been approved by all required reviewers and is ready for publishing.",
                        type: "ApprovalCompleted",
                        entityType: "Timetable",
                        entityId: timetableId,
                        url: $"/Timetables/Details/{timetableId}",
                        priority: "High",
                        iconClass: "bi-check-circle-fill text-success"
                    );
                }
            }
            catch { /* Ignore notification errors */ }

            try
            {
                await _activityLogService.LogTimetableActionAsync(
                    "Timetables.Approve",
                    timetable.Name,
                    $"{roleKey} approved timetable.");
                await _actSvc.LogAsync(timetableId, "ApprovalApproved", "Approval received", $"{decision.RequiredRoleName} approved the timetable.");
            }
            catch { /* Ignore activity log errors */ }
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task RejectAsync(int timetableId, int userId, string comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
            throw new Exception("Rejection reason is required.");

        comment = comment.Trim();

        var user = await _db.Users.FindAsync(userId);
        if (user == null || !user.IsActive) throw new Exception("User not found or inactive.");

        var roleKey = ResolveApprovalRoleKeyForCurrentUser(user.Role);
        if (roleKey == null) throw new Exception("User does not have a reviewer role.");

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var activeRequest = await GetActiveRequestAsync(timetableId);
            if (activeRequest == null) throw new Exception("No active approval request found.");

            var decision = activeRequest.Decisions.FirstOrDefault(d => d.RequiredRoleKey == roleKey.Value);
            if (decision == null) throw new Exception("No decision record found for your role.");

            if (decision.Decision == ApprovalDecisionStatus.Approved || decision.Decision == ApprovalDecisionStatus.Rejected)
                throw new ApplicationException("This approval step has already been processed.");
                
            if (decision.Decision != ApprovalDecisionStatus.Pending)
                throw new ApplicationException($"This timetable is not waiting for {decision.RequiredRoleName} approval yet.");

            var timetable = await _db.Timetables
                .Include(t => t.Program)
                    .ThenInclude(p => p!.Department)
                .FirstOrDefaultAsync(t => t.Id == timetableId);
            if (timetable == null || timetable.Status == TimetableStatus.Published || timetable.Status == TimetableStatus.Archived)
                throw new Exception("Timetable is in an invalid state for rejection.");

            ValidateReviewerScope(user, timetable);

            decision.Decision = ApprovalDecisionStatus.Rejected;
            decision.ApproverUserId = userId;
            decision.Comment = comment;
            decision.DecidedAt = DateTime.UtcNow;
            decision.UpdatedAt = DateTime.UtcNow;

            _db.TimetableApprovalDecisions.Update(decision);

            timetable.Status = TimetableStatus.NeedsRevision;
            activeRequest.Status = ApprovalRequestStatus.NeedsRevision;
            // activeRequest.IsActive remains true so it can be resubmitted.

            _db.Timetables.Update(timetable);
            _db.TimetableApprovalRequests.Update(activeRequest);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            // Notify submitter/creator about the rejection safely after commit
            try
            {
                await _notificationService.CreateAsync(
                    userId: activeRequest.SubmittedByUserId,
                    title: "Timetable Rejected",
                    message: $"{roleKey} rejected timetable '{timetable.Name}'. Reason: {comment}",
                    type: "ApprovalRejected",
                    entityType: "Timetable",
                    entityId: timetableId,
                    url: $"/Timetables/Details/{timetableId}",
                    priority: "High",
                    iconClass: "bi-x-circle text-danger"
                );
            }
            catch { /* Ignore notification errors */ }

            try
            {
                await _activityLogService.LogTimetableActionAsync(
                    "Timetables.Reject",
                    timetable.Name,
                    $"{roleKey} rejected timetable: {comment}");
                await _actSvc.LogAsync(timetableId, "ApprovalRejected", "Approval rejected", $"{decision.RequiredRoleName} rejected the timetable. Reason: {comment}");
            }
            catch { /* Ignore activity log errors */ }
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }



    private async Task NotifyReviewersOfSubmissionAsync(int requestId, string timetableName, ApprovalRoleKey? specificRole = null)
    {
        try 
        {
            var reviewers = new List<int>();

            if (specificRole == null || specificRole == ApprovalRoleKey.DeanOfFaculty)
            {
                reviewers.AddRange(await _db.Users.Where(u => u.Role == UserRole.DeanOfFaculty && u.IsActive).Select(u => u.Id).ToListAsync());
            }
            if (specificRole == null || specificRole == ApprovalRoleKey.HeadOfDepartment)
            {
                reviewers.AddRange(await _db.Users.Where(u => u.Role == UserRole.HeadOfDepartment && u.IsActive).Select(u => u.Id).ToListAsync());
            }
            if (specificRole == null || specificRole == ApprovalRoleKey.QualityOfficer)
            {
                reviewers.AddRange(await _db.Users.Where(u => u.Role == UserRole.QualityOfficer && u.IsActive).Select(u => u.Id).ToListAsync());
            }

            var allReviewers = reviewers.Distinct().ToList();

            if (allReviewers.Any())
            {
                var request = await _db.TimetableApprovalRequests.FindAsync(requestId);
                if (request != null)
                {
                    await _notificationService.CreateForUsersAsync(
                        userIds: allReviewers,
                        title: "New timetable awaiting your approval",
                        message: $"Timetable '{timetableName}' has been submitted and requires your review.",
                        type: "ApprovalSubmitted",
                        entityType: "Timetable",
                        entityId: request.TimetableId,
                        url: $"/Timetables/MyApprovalQueue",
                        priority: "High",
                        iconClass: "bi-clipboard-check text-primary"
                    );
                }
            }
        }
        catch { /* Ignore notification failure */ }
    }

    public async Task RepairApprovalWorkflowAsync(int timetableId)
    {
        var timetable = await _db.Timetables.FindAsync(timetableId);
        if (timetable == null) return;

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var allRequests = await _db.TimetableApprovalRequests
                .Include(r => r.Decisions)
                .Where(r => r.TimetableId == timetableId)
                .OrderByDescending(r => r.SubmissionNumber)
                .ThenByDescending(r => r.CreatedAt)
                .ToListAsync();

            if (!allRequests.Any()) return;

            var activeRequest = allRequests.First();
            
            // 1. Deactivate all others
            foreach (var req in allRequests.Skip(1))
            {
                req.IsActive = false;
                if (req.Status == ApprovalRequestStatus.Pending || req.Status == ApprovalRequestStatus.InReview)
                {
                    req.Status = ApprovalRequestStatus.NeedsRevision;
                    req.Notes = "Deactivated by System Repair.";
                }
                _db.TimetableApprovalRequests.Update(req);
            }

            activeRequest.IsActive = true;
            _db.TimetableApprovalRequests.Update(activeRequest);

            // 2. Fix decisions inside active request (remove duplicates, ensure order)
            var headDecisions = activeRequest.Decisions.Where(d => d.RequiredRoleKey == ApprovalRoleKey.HeadOfDepartment).OrderByDescending(d => d.DecidedAt ?? d.CreatedAt).ToList();
            var qualityDecisions = activeRequest.Decisions.Where(d => d.RequiredRoleKey == ApprovalRoleKey.QualityOfficer).OrderByDescending(d => d.DecidedAt ?? d.CreatedAt).ToList();
            var deanDecisions = activeRequest.Decisions.Where(d => d.RequiredRoleKey == ApprovalRoleKey.DeanOfFaculty).OrderByDescending(d => d.DecidedAt ?? d.CreatedAt).ToList();

            // Keep only the most recent one for each role, delete others
            var decisionsToDelete = new List<TimetableApprovalDecision>();
            if (headDecisions.Count > 1) decisionsToDelete.AddRange(headDecisions.Skip(1));
            if (qualityDecisions.Count > 1) decisionsToDelete.AddRange(qualityDecisions.Skip(1));
            if (deanDecisions.Count > 1) decisionsToDelete.AddRange(deanDecisions.Skip(1));

            if (decisionsToDelete.Any())
            {
                _db.TimetableApprovalDecisions.RemoveRange(decisionsToDelete);
                foreach (var d in decisionsToDelete) activeRequest.Decisions.Remove(d);
            }

            // Ensure we have exactly 3 decisions
            var finalHead = headDecisions.FirstOrDefault();
            var finalQuality = qualityDecisions.FirstOrDefault();
            var finalDean = deanDecisions.FirstOrDefault();

            if (finalHead == null)
            {
                finalHead = new TimetableApprovalDecision { ApprovalRequestId = activeRequest.Id, TimetableId = timetableId, RequiredRoleKey = ApprovalRoleKey.HeadOfDepartment, RequiredRoleName = "Head of Department", Decision = ApprovalDecisionStatus.Pending, CreatedAt = DateTime.UtcNow };
                _db.TimetableApprovalDecisions.Add(finalHead);
                activeRequest.Decisions.Add(finalHead);
            }
            if (finalQuality == null)
            {
                finalQuality = new TimetableApprovalDecision { ApprovalRequestId = activeRequest.Id, TimetableId = timetableId, RequiredRoleKey = ApprovalRoleKey.QualityOfficer, RequiredRoleName = "Quality Officer", Decision = ApprovalDecisionStatus.Waiting, CreatedAt = DateTime.UtcNow };
                _db.TimetableApprovalDecisions.Add(finalQuality);
                activeRequest.Decisions.Add(finalQuality);
            }
            if (finalDean == null)
            {
                finalDean = new TimetableApprovalDecision { ApprovalRequestId = activeRequest.Id, TimetableId = timetableId, RequiredRoleKey = ApprovalRoleKey.DeanOfFaculty, RequiredRoleName = "Dean of the Faculty", Decision = ApprovalDecisionStatus.Waiting, CreatedAt = DateTime.UtcNow };
                _db.TimetableApprovalDecisions.Add(finalDean);
                activeRequest.Decisions.Add(finalDean);
            }

            // 3. Rebuild Sequence Logic
            bool isRejected = finalHead.Decision == ApprovalDecisionStatus.Rejected || finalQuality.Decision == ApprovalDecisionStatus.Rejected || finalDean.Decision == ApprovalDecisionStatus.Rejected;
            
            if (isRejected)
            {
                activeRequest.Status = ApprovalRequestStatus.NeedsRevision;
                timetable.Status = TimetableStatus.NeedsRevision;
            }
            else if (finalDean.Decision == ApprovalDecisionStatus.Approved)
            {
                // Head=App, Quality=App, Dean=App
                finalHead.Decision = ApprovalDecisionStatus.Approved;
                finalQuality.Decision = ApprovalDecisionStatus.Approved;
                
                activeRequest.Status = ApprovalRequestStatus.Approved;
                timetable.Status = TimetableStatus.Approved;
            }
            else if (finalQuality.Decision == ApprovalDecisionStatus.Approved)
            {
                // Head=App, Quality=App, Dean=Pending
                finalHead.Decision = ApprovalDecisionStatus.Approved;
                finalDean.Decision = ApprovalDecisionStatus.Pending;
                
                activeRequest.Status = ApprovalRequestStatus.InReview;
                timetable.Status = TimetableStatus.UnderReview;
            }
            else if (finalHead.Decision == ApprovalDecisionStatus.Approved)
            {
                // Head=App, Quality=Pending, Dean=Waiting
                finalQuality.Decision = ApprovalDecisionStatus.Pending;
                finalDean.Decision = ApprovalDecisionStatus.Waiting;

                activeRequest.Status = ApprovalRequestStatus.InReview;
                timetable.Status = TimetableStatus.UnderReview;
            }
            else
            {
                // None Approved
                finalHead.Decision = ApprovalDecisionStatus.Pending;
                finalQuality.Decision = ApprovalDecisionStatus.Waiting;
                finalDean.Decision = ApprovalDecisionStatus.Waiting;

                activeRequest.Status = ApprovalRequestStatus.Pending;
                timetable.Status = timetable.Status == TimetableStatus.Draft ? TimetableStatus.Draft : TimetableStatus.SubmittedForApproval;
            }

            _db.Timetables.Update(timetable);
            _db.TimetableApprovalRequests.Update(activeRequest);

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            
            _logger.LogInformation("RepairApprovalWorkflowAsync completed successfully for Timetable {TimetableId}", timetableId);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Failed to repair approval workflow for Timetable {TimetableId}", timetableId);
            throw;
        }
    }
}