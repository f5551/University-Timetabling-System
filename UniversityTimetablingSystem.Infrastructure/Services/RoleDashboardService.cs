using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.DTOs.Dashboard;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class RoleDashboardService : IRoleDashboardService
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;

    public RoleDashboardService(AppDbContext db, INotificationService notifications)
    {
        _db = db;
        _notifications = notifications;
    }

    public async Task<DashboardIndexDto> GetDashboardAsync(int userId, IEnumerable<string> roles, string userName)
    {
        var roleList = roles.ToList();
        var dashboardType = DetermineDashboardType(roleList);

        var dto = new DashboardIndexDto
        {
            CurrentUserName = userName,
            CurrentRoleNames = roleList,
            DashboardType = dashboardType,
            UnreadNotificationsCount = await _notifications.GetUnreadCountAsync(userId)
        };

        // Fetch Recent Activities (Last 5)
        dto.RecentActivities = await _db.ActivityLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(5)
            .Select(a => new ActivityLogDto
            {
                Id = a.Id,
                Action = a.Action,
                Title = a.EntityDisplayName ?? a.EntityName ?? "System Action",
                Description = a.Description ?? string.Empty,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync();

        // Fetch appropriate sub-dashboard data
        switch (dashboardType)
        {
            case DashboardType.Admin:
                dto.AdminSummary = await GetAdminDashboardAsync(userId);
                break;
            case DashboardType.AcademicCoordinator:
                dto.AcademicCoordinatorSummary = await GetAcademicCoordinatorDashboardAsync(userId);
                break;
            case DashboardType.ApprovalReviewer:
                dto.ApprovalReviewerSummary = await GetApprovalReviewerDashboardAsync(userId, roleList);
                break;
            case DashboardType.ProgramOfficer:
                dto.ProgramOfficerSummary = await GetProgramOfficerDashboardAsync(userId);
                break;
            case DashboardType.Instructor:
                dto.InstructorSummary = await GetInstructorDashboardAsync(userId);
                break;
            case DashboardType.Viewer:
                dto.ViewerSummary = await GetViewerDashboardAsync(userId);
                break;
        }

        return dto;
    }

    private DashboardType DetermineDashboardType(List<string> roles)
    {
        if (roles.Contains("System Administrator")) return DashboardType.Admin;
        if (roles.Contains("Academic Coordinator") || roles.Contains("Timetable Coordinator")) return DashboardType.AcademicCoordinator;
        if (roles.Contains("Dean of the Faculty") || roles.Contains("Head of Department") || roles.Contains("Quality Officer")) return DashboardType.ApprovalReviewer;
        if (roles.Contains("Program Officer")) return DashboardType.ProgramOfficer;
        if (roles.Contains("Instructor")) return DashboardType.Instructor;
        return DashboardType.Viewer;
    }

    public async Task<AdminDashboardSummaryDto> GetAdminDashboardAsync(int userId)
    {
        var dto = new AdminDashboardSummaryDto();

        dto.TotalColleges = await _db.Colleges.AsNoTracking().CountAsync();
        dto.TotalDepartments = await _db.Departments.AsNoTracking().CountAsync();
        dto.TotalPrograms = await _db.Programs.AsNoTracking().CountAsync();
        dto.TotalCourses = await _db.Courses.AsNoTracking().CountAsync();
        dto.TotalInstructors = await _db.Instructors.AsNoTracking().CountAsync();
        dto.TotalStudentGroups = await _db.Groups.AsNoTracking().CountAsync();
        dto.TotalRooms = await _db.Rooms.AsNoTracking().CountAsync();
        dto.ActiveUsers = await _db.Users.AsNoTracking().CountAsync(u => u.IsActive);

        // Timetable statuses
        var timetables = await _db.Timetables.AsNoTracking().Select(t => t.Status).ToListAsync();
        dto.TimetablesDraft = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Draft).Count();
        dto.TimetablesGenerated = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Generated).Count();
        dto.TimetablesSubmitted = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.SubmittedForApproval).Count();
        dto.TimetablesUnderReview = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.UnderReview).Count();
        dto.TimetablesNeedsRevision = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.NeedsRevision).Count();
        dto.TimetablesApproved = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Approved).Count();
        dto.TimetablesPublished = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Published).Count();

        dto.PendingApprovalRequests = await _db.TimetableApprovalRequests.AsNoTracking().CountAsync(r => r.Status == UniversityTimetablingSystem.Domain.Enums.ApprovalRequestStatus.Pending);

        // Quality overview (simplified)
        dto.CriticalConflicts = await _db.ScheduleConflicts.AsNoTracking().CountAsync(c => c.Severity == "Critical");
        dto.WarningConflicts = await _db.ScheduleConflicts.AsNoTracking().CountAsync(c => c.Severity == "Warning");
        dto.UnscheduledSessions = await _db.UnscheduledSessions.AsNoTracking().CountAsync();

        return dto;
    }

    public async Task<AcademicCoordinatorDashboardDto> GetAcademicCoordinatorDashboardAsync(int userId)
    {
        var dto = new AcademicCoordinatorDashboardDto();

        var timetables = await _db.Timetables.AsNoTracking().Select(t => t.Status).ToListAsync();
        dto.DraftTimetables = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Draft).Count();
        dto.GeneratedTimetables = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Generated).Count();
        dto.SubmittedTimetables = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.SubmittedForApproval).Count();
        dto.ApprovedTimetables = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Approved).Count();
        dto.PublishedTimetables = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Published).Count();

        dto.ReadyToPublish = dto.ApprovedTimetables;

        var allConflicts = await _db.ScheduleConflicts.AsNoTracking()
            .Select(c => new { c.TimetableId })
            .Distinct()
            .ToListAsync();
        dto.TimetablesWithConflicts = allConflicts.Count;

        dto.TotalUnscheduledSessions = await _db.UnscheduledSessions.AsNoTracking().CountAsync();
        
        dto.LabSplitPlansCount = await _db.TimetableLabSubgroups.AsNoTracking().Select(l => l.TimetableId).Distinct().CountAsync();

        // simplified metrics
        dto.TimetablesNeedingManualEdit = dto.GeneratedTimetables; // example
        dto.TimetablesReadyToSubmit = dto.GeneratedTimetables;
        dto.TimetablesNeedingRevision = timetables.Where(s => s == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.NeedsRevision).Count();

        return dto;
    }

    public async Task<ApprovalReviewerDashboardDto> GetApprovalReviewerDashboardAsync(int userId, IEnumerable<string> roles)
    {
        var dto = new ApprovalReviewerDashboardDto();

        var decisions = await _db.TimetableApprovalDecisions.AsNoTracking()
            .Where(d => d.ApproverUserId == userId)
            .ToListAsync();

        dto.ApprovedByMe = decisions.Count(d => d.Decision == UniversityTimetablingSystem.Domain.Enums.ApprovalDecisionStatus.Approved);
        dto.RejectedByMe = decisions.Count(d => d.Decision == UniversityTimetablingSystem.Domain.Enums.ApprovalDecisionStatus.Rejected);

        var currentUser = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey? userApprovalRole = currentUser?.Role switch
        {
            UniversityTimetablingSystem.Domain.Enums.UserRole.DeanOfFaculty => UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey.DeanOfFaculty,
            UniversityTimetablingSystem.Domain.Enums.UserRole.HeadOfDepartment => UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey.HeadOfDepartment,
            UniversityTimetablingSystem.Domain.Enums.UserRole.QualityOfficer => UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey.QualityOfficer,
            _ => null
        };

        // Find pending reviews for this user (respecting workflow step and college/department scope)
        var reqQuery = _db.TimetableApprovalRequests.AsNoTracking()
            .Include(r => r.Timetable)
                .ThenInclude(t => t!.Program)
                    .ThenInclude(p => p!.Department)
            .Include(r => r.Timetable)
                .ThenInclude(t => t!.Semester)
            .Include(r => r.Decisions)
            .Where(r => r.IsActive && (r.Status == UniversityTimetablingSystem.Domain.Enums.ApprovalRequestStatus.Pending || r.Status == UniversityTimetablingSystem.Domain.Enums.ApprovalRequestStatus.InReview));

        if (userApprovalRole.HasValue)
        {
            reqQuery = reqQuery.Where(r => r.Decisions.Any(d => d.RequiredRoleKey == userApprovalRole.Value && d.Decision == UniversityTimetablingSystem.Domain.Enums.ApprovalDecisionStatus.Pending));
        }
        if (currentUser != null)
        {
            if (currentUser.Role == UniversityTimetablingSystem.Domain.Enums.UserRole.DeanOfFaculty && currentUser.CollegeId.HasValue)
            {
                reqQuery = reqQuery.Where(r => r.Timetable != null && r.Timetable.Program != null && r.Timetable.Program.Department != null && r.Timetable.Program.Department.CollegeId == currentUser.CollegeId.Value);
            }
            else if ((currentUser.Role == UniversityTimetablingSystem.Domain.Enums.UserRole.HeadOfDepartment || currentUser.Role == UniversityTimetablingSystem.Domain.Enums.UserRole.QualityOfficer) && currentUser.DepartmentId.HasValue)
            {
                reqQuery = reqQuery.Where(r => r.Timetable != null && r.Timetable.Program != null && r.Timetable.Program.DepartmentId == currentUser.DepartmentId.Value);
            }
        }

        var activeRequests = await reqQuery
            .OrderByDescending(r => r.SubmittedAt)
            .ToListAsync();
            
        var tIds = activeRequests.Select(r => r.TimetableId).ToList();
        var conflictsCountMap = await _db.ScheduleConflicts.AsNoTracking().Where(c => tIds.Contains(c.TimetableId) && c.Status == "Pending").GroupBy(c => c.TimetableId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C);
        var unscheduledCountMap = await _db.UnscheduledSessions.AsNoTracking().Where(c => tIds.Contains(c.TimetableId)).GroupBy(c => c.TimetableId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C);

        var pendingQueue = new List<MyApprovalQueuePreviewDto>();

        foreach (var req in activeRequests)
        {
            if (req.Timetable == null || req.Timetable.Program == null) continue;
            
            // Check if user has already reviewed this
            bool alreadyReviewed = decisions.Any(d => d.ApprovalRequestId == req.Id);
            if (alreadyReviewed) continue;
            
            int conflicts = conflictsCountMap.ContainsKey(req.TimetableId) ? conflictsCountMap[req.TimetableId] : 0;
            int unscheduled = unscheduledCountMap.ContainsKey(req.TimetableId) ? unscheduledCountMap[req.TimetableId] : 0;

            pendingQueue.Add(new MyApprovalQueuePreviewDto
            {
                TimetableId = req.TimetableId,
                ProgramName = req.Timetable.Program.NameEn,
                SemesterName = req.Timetable.Semester?.NameEn ?? "-",
                SubmittedAt = req.SubmittedAt,
                OverallProgress = 100, // Hardcoded for simplicity
                ConflictsCount = conflicts,
                UnscheduledCount = unscheduled
            });
        }

        dto.PendingReviews = pendingQueue.Count;
        dto.MyApprovalQueuePreview = pendingQueue.Take(5).ToList();
        
        dto.NeedsRevision = await _db.Timetables.AsNoTracking().CountAsync(t => t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.NeedsRevision);
        dto.RecentSubmissions = activeRequests.Count;

        if (roles.Contains("Quality Officer"))
        {
            dto.CriticalConflicts = await _db.ScheduleConflicts.AsNoTracking().CountAsync(c => c.Severity == "Critical");
            dto.TimetablesWithWarnings = await _db.ScheduleConflicts.AsNoTracking().Where(c => c.Severity == "Warning").Select(c => c.TimetableId).Distinct().CountAsync();
            dto.UnscheduledSessions = await _db.UnscheduledSessions.AsNoTracking().CountAsync();
        }

        return dto;
    }

    public async Task<ProgramOfficerDashboardDto> GetProgramOfficerDashboardAsync(int userId)
    {
        var dto = new ProgramOfficerDashboardDto();
        
        var user = await _db.Users.AsNoTracking().Include(u => u.Department).FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null || user.DepartmentId == null)
        {
            dto.HasLinkedPrograms = false;
            return dto;
        }

        var programs = await _db.Programs.AsNoTracking().Where(p => p.DepartmentId == user.DepartmentId).ToListAsync();
        if (!programs.Any())
        {
            dto.HasLinkedPrograms = false;
            return dto;
        }

        dto.HasLinkedPrograms = true;
        dto.ProgramsIManage = programs.Count;
        
        var programIds = programs.Select(p => (int?)p.Id).ToList();
        
        dto.Courses = await _db.CoursePrograms.AsNoTracking().Where(cp => programIds.Contains(cp.ProgramId)).Select(cp => cp.CourseId).Distinct().CountAsync();
        dto.StudentGroups = await _db.Groups.AsNoTracking().Where(g => programIds.Contains(g.ProgramId)).CountAsync();
        dto.Timetables = await _db.Timetables.AsNoTracking().Where(t => programIds.Contains(t.ProgramId)).CountAsync();

        // Simplified issues
        dto.CoursesWithoutInstructor = 0; // Requires complex join
        dto.CoursesWithoutLinkedGroups = 0;
        dto.TimetablesNeedingAttention = await _db.Timetables.AsNoTracking().Where(t => programIds.Contains(t.ProgramId) && (t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Draft || t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.NeedsRevision)).CountAsync();

        return dto;
    }

    public async Task<InstructorDashboardDto> GetInstructorDashboardAsync(int userId)
    {
        var dto = new InstructorDashboardDto();

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null)
        {
            dto.HasLinkedProfile = false;
            return dto;
        }

        var instructor = await _db.Instructors.AsNoTracking().FirstOrDefaultAsync(i => i.UserId == user.Id);
        if (instructor == null && !string.IsNullOrWhiteSpace(user.Email))
        {
            instructor = await _db.Instructors.AsNoTracking().FirstOrDefaultAsync(i => i.Email == user.Email);
        }
        if (instructor == null && int.TryParse(user.Username, out var parsedInstId))
        {
            instructor = await _db.Instructors.AsNoTracking().FirstOrDefaultAsync(i => i.Id == parsedInstId);
        }

        if (instructor == null)
        {
            dto.HasLinkedProfile = false;
            return dto;
        }

        dto.HasLinkedProfile = true;

        var myEntries = await _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Group)
            .Include(e => e.Room)
            .Include(e => e.TimeSlot)
            .Where(e => e.InstructorId == instructor.Id && e.Timetable!.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Published)
            .ToListAsync();

        dto.MyCourses = myEntries.Select(e => e.CourseId).Distinct().Count();
        dto.MyWeeklySessions = myEntries.Count;
        dto.MyStudentGroups = myEntries.Where(e => e.GroupId > 0).Select(e => e.GroupId).Distinct().Count();

        var today = DateTime.UtcNow.DayOfWeek.ToString();
        var todayEntries = myEntries.Where(e => e.Day.ToString().Equals(today, StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.TimeSlot?.OrderIndex ?? 0).ToList();
        
        dto.MyTodaySessions = todayEntries.Count;

        dto.TodaySchedule = todayEntries.Select(e => new InstructorSessionPreviewDto
        {
            CourseName = e.Course?.NameEn ?? "Unknown",
            GroupName = e.Group?.Name ?? "Unknown",
            RoomName = e.Room?.Name ?? "TBA",
            TimeRange = e.TimeSlot != null ? $"{e.TimeSlot.StartTime:hh\\:mm} - {e.TimeSlot.EndTime:hh\\:mm}" : "TBA",
            Day = e.Day.ToString()
        }).ToList();

        dto.UpcomingSessions = myEntries.OrderBy(e => e.Day).ThenBy(e => e.TimeSlot?.OrderIndex ?? 0).Take(5).Select(e => new InstructorSessionPreviewDto
        {
            CourseName = e.Course?.NameEn ?? "Unknown",
            GroupName = e.Group?.Name ?? "Unknown",
            RoomName = e.Room?.Name ?? "TBA",
            TimeRange = e.TimeSlot != null ? $"{e.TimeSlot.StartTime:hh\\:mm} - {e.TimeSlot.EndTime:hh\\:mm}" : "TBA",
            Day = e.Day.ToString()
        }).ToList();

        return dto;
    }

    public async Task<ViewerDashboardDto> GetViewerDashboardAsync(int userId)
    {
        var dto = new ViewerDashboardDto();

        var published = await _db.Timetables.AsNoTracking()
            .Include(t => t.Program)
            .Include(t => t.Semester)
            .Where(t => t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Published)
            .OrderByDescending(t => t.Id)
            .ToListAsync();

        dto.PublishedTimetablesCount = published.Count;
        dto.RecentPublishedSchedules = published.Take(5).Select(t => new PublishedTimetablePreviewDto
        {
            TimetableId = t.Id,
            Title = t.Program?.NameEn ?? $"Timetable #{t.Id}",
            Semester = t.Semester?.NameEn ?? "Unknown",
            PublishedAt = DateTime.UtcNow // Assuming published recently for preview
        }).ToList();

        return dto;
    }
}

