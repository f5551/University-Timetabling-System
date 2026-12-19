using System;
using System.Collections.Generic;

namespace UniversityTimetablingSystem.Application.DTOs.Timetable
{
    public class SessionDiagnosticMatrix
    {
        public int Version { get; set; } = 1;
        public string MainReason { get; set; } = string.Empty;
        
        public DiagnosticSummary Summary { get; set; } = new DiagnosticSummary();
        public List<DiagnosticMatrixEntry> Matrix { get; set; } = new List<DiagnosticMatrixEntry>();
        public AlternativeSuggestions Suggestions { get; set; } = new AlternativeSuggestions();
        
        public List<GroupConsecutiveBlockSummary> ConsecutiveBlockSummaries { get; set; } = new List<GroupConsecutiveBlockSummary>();
        public List<ProtectedWindowDiagnostic> ProtectedWindows { get; set; } = new List<ProtectedWindowDiagnostic>();
        public List<RebalancingOpportunity> RebalancingOpportunities { get; set; } = new List<RebalancingOpportunity>();
    }

    public class DiagnosticSummary
    {
        public int EvaluatedSlots { get; set; }
        public int RejectedByGroup { get; set; }
        public int RejectedByInstructor { get; set; }
        public int RejectedByRoom { get; set; }
        public int MatchingLabsCount { get; set; }
        public List<string> PracticalInstructorsChecked { get; set; } = new List<string>();
    }

    public class DiagnosticMatrixEntry
    {
        public int Day { get; set; }
        public string DayName { get; set; } = string.Empty;
        public int TimeSlotId { get; set; }
        public string TimeSlotName { get; set; } = string.Empty;
        
        public bool IsGroupFree { get; set; }
        public bool IsSubgroupFree { get; set; }
        public bool IsInstructorFree { get; set; }
        public int FreePracticalInstructorsCount { get; set; }
        
        public bool IsLabAvailable { get; set; }
        public int AvailableLabsCount { get; set; }
        
        public string? BlockingTimetable { get; set; }
        public string? BlockingCourse { get; set; }
        public string FinalReason { get; set; } = string.Empty;
        public List<string> BlockingSessions { get; set; } = new List<string>();
    }

    public class AlternativeSuggestions
    {
        public List<string> SuggestedInstructors { get; set; } = new List<string>();
        public List<string> SuggestedLabSlots { get; set; } = new List<string>();
        public List<string> SuggestedGroups { get; set; } = new List<string>();
        public List<string> SuggestedRooms { get; set; } = new List<string>();
    }

    public class GroupConsecutiveBlockSummary
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public int RequiredBlocks { get; set; }
        public int ProtectedWindowsCreated { get; set; }
        public int ProtectedWindowsPreserved { get; set; }
        public int UsedByOwner { get; set; }
        public int ViolatedByPractical { get; set; }
        public int Released { get; set; }
        public int Unavailable { get; set; }
        public int SuccessfullyScheduled { get; set; }
        public int RemainingUnscheduled { get; set; }
    }

    public class ProtectedWindowDiagnostic
    {
        public string OwnerSessionKey { get; set; } = string.Empty;
        public string CourseCode { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public string InstructorName { get; set; } = string.Empty;
        public int Day { get; set; }
        public string DayName { get; set; } = string.Empty;
        public int FirstSlotId { get; set; }
        public string FirstSlotName { get; set; } = string.Empty;
        public int SecondSlotId { get; set; }
        public string SecondSlotName { get; set; } = string.Empty;
        public int? PreferredRoomId { get; set; }
        public string PreferredRoomName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? ViolationDetails { get; set; }
    }

    public class RebalancingOpportunity
    {
        public string FailedCourseCode { get; set; } = string.Empty;
        public string FailedGroupName { get; set; } = string.Empty;
        public int TargetDay { get; set; }
        public string TargetDayName { get; set; } = string.Empty;
        public int TargetFirstSlotId { get; set; }
        public string TargetFirstSlotName { get; set; } = string.Empty;
        public int TargetSecondSlotId { get; set; }
        public string TargetSecondSlotName { get; set; } = string.Empty;

        public int BlockingSessionId { get; set; }
        public string BlockingCourse { get; set; } = string.Empty;
        public string BlockingGroup { get; set; } = string.Empty;
        public string BlockingInstructor { get; set; } = string.Empty;
        public string BlockingRoom { get; set; } = string.Empty;
        public bool IsMovable { get; set; }
        public string? CannotMoveReason { get; set; }
        public string? CannotMoveReasonCode { get; set; }

        public List<RebalancingAlternative> Alternatives { get; set; } = new List<RebalancingAlternative>();
    }

    public class RebalancingAlternative
    {
        public int Day { get; set; }
        public string DayName { get; set; } = string.Empty;
        public int FirstSlotId { get; set; }
        public string FirstSlotName { get; set; } = string.Empty;
        public int? SecondSlotId { get; set; }
        public string? SecondSlotName { get; set; }
        public int RoomId { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public int Score { get; set; }
        public string ImpactSummary { get; set; } = string.Empty;
    }
}
