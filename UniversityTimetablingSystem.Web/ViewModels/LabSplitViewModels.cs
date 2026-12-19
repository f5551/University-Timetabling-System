using System.Collections.Generic;

namespace UniversityTimetablingSystem.Web.ViewModels
{
    public class LabSplitPreviewRequestVm
    {
        public int? TimetableId { get; set; }
        public int ProgramId { get; set; }
        public int SemesterId { get; set; }
        public int? StudyYear { get; set; }
        public List<int> SelectedGroupIds { get; set; } = new();
    }

    public class LabSplitPreviewResultVm
    {
        public List<LabSplitCourseItemVm> Courses { get; set; } = new();
        public List<string> GlobalWarnings { get; set; } = new();
        
        public string InputSignature { get; set; } = "";
        public int TotalPracticalCourses { get; set; }
        public int GroupsNeedingSplit { get; set; }
        public int TotalSubgroups { get; set; }
        public int TotalWastedSeats { get; set; }
    }

    public class LabSplitCourseItemVm
    {
        public int CourseId { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string SessionType { get; set; } = ""; // Lab, Practical, etc.
        public int TheoryHours { get; set; }
        public int TutorialHours { get; set; }
        public int PracticalHours { get; set; }
        public int SessionsPerWeek { get; set; }
        public int PracticalSessionsPerWeek { get; set; }
        public int SessionDurationMinutes { get; set; }
        public string? RequiredRoomType { get; set; }
        public int? PracticalInstructorId { get; set; }
        public string? PracticalInstructorName { get; set; }
        public int SuitableLabsCount { get; set; }
        public int MinLabCapacity { get; set; }
        public int MaxLabCapacity { get; set; }
        public int EffectiveLabCapacity { get; set; }
        public List<string> CourseWarnings { get; set; } = new();

        public List<LabSplitGroupItemVm> Groups { get; set; } = new();
    }

    public class LabSplitGroupItemVm
    {
        public int GroupId { get; set; }
        public string MainGroupName { get; set; } = "";
        public int StudentCount { get; set; }
        public bool NeedsSplit { get; set; }
        public int SplitCount { get; set; }
        
        public int? RecommendedRoomId { get; set; }
        public string? RecommendedLabCode { get; set; }
        public string? RecommendedRoomName { get; set; }
        public string? BuildingName { get; set; }
        public string? FloorName { get; set; }
        public string? RoomType { get; set; }
        public int RecommendedLabCapacity { get; set; }
        public int WastedSeats { get; set; }

        public List<LabSubgroupPreviewItemVm> Subgroups { get; set; } = new();
    }

    public class LabSubgroupPreviewItemVm
    {
        public int Sequence { get; set; }
        public string SubgroupName { get; set; } = "";
        public int StudentCount { get; set; }
        public int? RecommendedRoomId { get; set; }
        public string? RecommendedLabCode { get; set; }
        public string? RecommendedRoomName { get; set; }
        public string? BuildingName { get; set; }
        public string? FloorName { get; set; }
        public string? RoomType { get; set; }
        public int RecommendedLabCapacity { get; set; }
        public int WastedSeats { get; set; }
        public string? Warning { get; set; }
    }
}
