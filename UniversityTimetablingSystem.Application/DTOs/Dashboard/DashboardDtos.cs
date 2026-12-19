using System;
using System.Collections.Generic;

namespace UniversityTimetablingSystem.Application.DTOs.Dashboard;

public enum DashboardType
{
    Admin,
    AcademicCoordinator,
    ApprovalReviewer,
    ProgramOfficer,
    Instructor,
    Viewer
}

public class DashboardIndexDto
{
    public string CurrentUserName { get; set; } = string.Empty;
    public List<string> CurrentRoleNames { get; set; } = new();
    public DashboardType DashboardType { get; set; }

    public AdminDashboardSummaryDto? AdminSummary { get; set; }
    public AcademicCoordinatorDashboardDto? AcademicCoordinatorSummary { get; set; }
    public ApprovalReviewerDashboardDto? ApprovalReviewerSummary { get; set; }
    public ProgramOfficerDashboardDto? ProgramOfficerSummary { get; set; }
    public InstructorDashboardDto? InstructorSummary { get; set; }
    public ViewerDashboardDto? ViewerSummary { get; set; }

    public int UnreadNotificationsCount { get; set; }
    public List<ActivityLogDto> RecentActivities { get; set; } = new();
}

public class ActivityLogDto
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class AdminDashboardSummaryDto
{
    public int TotalColleges { get; set; }
    public int TotalDepartments { get; set; }
    public int TotalPrograms { get; set; }
    public int TotalCourses { get; set; }
    public int TotalInstructors { get; set; }
    public int TotalStudentGroups { get; set; }
    public int TotalRooms { get; set; }
    public int ActiveUsers { get; set; }

    public int TimetablesDraft { get; set; }
    public int TimetablesGenerated { get; set; }
    public int TimetablesSubmitted { get; set; }
    public int TimetablesUnderReview { get; set; }
    public int TimetablesNeedsRevision { get; set; }
    public int TimetablesApproved { get; set; }
    public int TimetablesPublished { get; set; }

    public int PendingApprovalRequests { get; set; }
    
    public int CriticalConflicts { get; set; }
    public int WarningConflicts { get; set; }
    public int UnscheduledSessions { get; set; }
    public int RoomUtilizationIssues { get; set; }
}

public class AcademicCoordinatorDashboardDto
{
    public int DraftTimetables { get; set; }
    public int GeneratedTimetables { get; set; }
    public int SubmittedTimetables { get; set; }
    public int ApprovedTimetables { get; set; }
    public int PublishedTimetables { get; set; }
    
    public int TimetablesWithConflicts { get; set; }
    public int TotalUnscheduledSessions { get; set; }
    public int ReadyToPublish { get; set; }

    public int TimetableGenerationHealth { get; set; } // e.g. % of success
    public int LabSplitPlansCount { get; set; }
    public int RoomAvailabilityWarnings { get; set; }
    public int StudentGroupLoadWarnings { get; set; }

    public int TimetablesNeedingManualEdit { get; set; }
    public int TimetablesReadyToSubmit { get; set; }
    public int TimetablesNeedingRevision { get; set; }
}

public class ApprovalReviewerDashboardDto
{
    public int PendingReviews { get; set; }
    public int ApprovedByMe { get; set; }
    public int RejectedByMe { get; set; }
    public int NeedsRevision { get; set; }
    public int RecentSubmissions { get; set; }

    public List<MyApprovalQueuePreviewDto> MyApprovalQueuePreview { get; set; } = new();

    // Quality KPIs (Optional for Quality Officer)
    public int? CriticalConflicts { get; set; }
    public int? TimetablesWithWarnings { get; set; }
    public int? UnscheduledSessions { get; set; }
}

public class MyApprovalQueuePreviewDto
{
    public int TimetableId { get; set; }
    public string ProgramName { get; set; } = string.Empty;
    public string SemesterName { get; set; } = string.Empty;
    public DateTime SubmittedAt { get; set; }
    public int OverallProgress { get; set; }
    public int ConflictsCount { get; set; }
    public int UnscheduledCount { get; set; }
}

public class ProgramOfficerDashboardDto
{
    public bool HasLinkedPrograms { get; set; }
    public int ProgramsIManage { get; set; }
    public int Courses { get; set; }
    public int StudentGroups { get; set; }
    public int Timetables { get; set; }
    public int CourseAssignmentIssues { get; set; }

    public int CoursesWithoutInstructor { get; set; }
    public int CoursesWithoutLinkedGroups { get; set; }
    public int GroupsWithHighLoad { get; set; }
    public int TimetablesNeedingAttention { get; set; }
}

public class InstructorDashboardDto
{
    public bool HasLinkedProfile { get; set; }
    public int MyCourses { get; set; }
    public int MyWeeklySessions { get; set; }
    public int MyTodaySessions { get; set; }
    public int MyStudentGroups { get; set; }

    public List<InstructorSessionPreviewDto> TodaySchedule { get; set; } = new();
    public List<InstructorSessionPreviewDto> UpcomingSessions { get; set; } = new();
}

public class InstructorSessionPreviewDto
{
    public string CourseName { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string RoomName { get; set; } = string.Empty;
    public string TimeRange { get; set; } = string.Empty;
    public string Day { get; set; } = string.Empty;
}

public class ViewerDashboardDto
{
    public int PublishedTimetablesCount { get; set; }
    public List<PublishedTimetablePreviewDto> RecentPublishedSchedules { get; set; } = new();
}

public class PublishedTimetablePreviewDto
{
    public int TimetableId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Semester { get; set; } = string.Empty;
    public DateTime PublishedAt { get; set; }
}
