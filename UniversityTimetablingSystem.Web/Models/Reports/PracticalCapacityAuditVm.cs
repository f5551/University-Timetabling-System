using Microsoft.AspNetCore.Mvc.Rendering;

namespace UniversityTimetablingSystem.Web.ViewModels.Reports
{
    public class PracticalCapacityAuditReportVm : ReportFilterBase
    {
        public int? SemesterId { get; set; }
        public int? ProgramId { get; set; }
        public int? StudyYear { get; set; }
        public string? Scope { get; set; }
        public int? TimetableId { get; set; }

        public List<SelectListItem> Semesters { get; set; } = new();
        public List<SelectListItem> Programs { get; set; } = new();
        public List<SelectListItem> StudyYears { get; set; } = new();
        public List<SelectListItem> Scopes { get; set; } = new();
        public List<SelectListItem> Timetables { get; set; } = new();
        
        public PracticalCapacityAuditVm? Audit { get; set; }
    }

    public class PracticalCapacityAuditVm
    {
        public int PlannedPracticalDemand { get; set; }
        public int EnginePracticalDemand { get; set; }
        public int PlannedVsEngineMismatch { get; set; }

        // Scheduled
        public int ScheduledInLabs { get; set; }
        public int ScheduledInStudioOrComputerLab { get; set; }
        public int ScheduledInInvalidRooms { get; set; }
        public int TotalScheduled { get; set; }
        
        public int RemainingLabSlots => LabCapacity - ScheduledInLabs;
        public int UnscheduledRequiringLab { get; set; }
        public int LabSpecificShortage => UnscheduledRequiringLab - RemainingLabSlots > 0 ? UnscheduledRequiringLab - RemainingLabSlots : 0;
        public int RemainingStudioSlots => StudioCapacity - ScheduledInStudioOrComputerLab;
        
        // Unscheduled Breakdown
        public int UnscheduledPracticalSessions { get; set; }
        public int UnscheduledNoLabAvailable { get; set; }
        public int UnscheduledInstructorBusy { get; set; }
        public int UnscheduledGroupBusy { get; set; }
        public int UnscheduledNoIntersection { get; set; }
        public int UnscheduledMissingInstructor { get; set; }
        public int UnscheduledOther { get; set; }

        // Capacity
        public int LabRoomsCount { get; set; }
        public int StudioRoomsCount { get; set; }
        public int ComputerLabRoomsCount { get; set; }
        public int SlotsPerRoom { get; set; }
        public bool IsFallbackCapacity { get; set; }
        public int LabCapacity { get; set; }
        public int StudioCapacity { get; set; }
        public int ComputerLabCapacity { get; set; }
        public int TotalPracticalCompatibleCapacity { get; set; }
        public int UsedPracticalCompatibleSlots { get; set; }
        public int RemainingPracticalCompatibleSlots { get; set; }
        
        // Display Text
        public string Conclusion { get; set; } = "";
        public List<string> SuggestedFixes { get; set; } = new();

        public List<MissingPracticalSessionInfo> DetailedEntries { get; set; } = new();
        public List<PlannedVsEngineMismatchDetail> MismatchDetails { get; set; } = new();
        public List<RebalancingOpportunity> RebalancingOpportunities { get; set; } = new();
    }

    public class PlannedVsEngineMismatchDetail
    {
        public int TimetableId { get; set; }
        public string TimetableName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string ProgramName { get; set; } = "";
        public string Group { get; set; } = "";
        public int EffectiveLabHours { get; set; }
        public int LabSubgroupsUsed { get; set; }
        public int PlannedSessions { get; set; }
        public int EngineSessions { get; set; }
        public int Difference { get; set; }
        public string PossibleCause { get; set; } = "";
    }

    public class MissingPracticalSessionInfo
    {
        public string TimetableName { get; set; } = "";
        public string ProgramName { get; set; } = "";
        public int? StudyYear { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string MainGroup { get; set; } = "";
        public string LabSubgroup { get; set; } = "";
        
        // Scheduled in Lab / Scheduled in Studio / Scheduled in ComputerLab / Unscheduled / Invalid Room Type / Unknown
        public string Status { get; set; } = "";
        public string RoomName { get; set; } = "";
        public string RoomType { get; set; } = "";
        public string Day { get; set; } = "";
        public string TimeSlot { get; set; } = "";
        public string Instructor { get; set; } = "";
        public string FailureReason { get; set; } = "";

        // Actions
        public int? TimetableId { get; set; }
        public int? CourseId { get; set; }
        public int? UnscheduledSessionId { get; set; }
        public int? ScheduleEntryId { get; set; }
    }

    public class RebalancingOpportunity
    {
        public int ScheduleEntryId { get; set; }
        public int TimetableId { get; set; }
        public string TimetableName { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string Group { get; set; } = "";
        public string CurrentRoom { get; set; } = "";
        public string RequiredRoomType { get; set; } = "";
        public bool IsStudioCompatible { get; set; }
        public string SuggestedStudioRoom { get; set; } = "";
        public string DayTime { get; set; } = "";
    }
}
