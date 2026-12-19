using System;
using System.Collections.Generic;

namespace UniversityTimetablingSystem.Web.ViewModels.Rooms;

public class RoomDetailsPanelVm
{
    public int RoomId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Building { get; set; } = "";
    public int? Floor { get; set; }
    public int Capacity { get; set; }
    public string Type { get; set; } = "";
    public bool IsActive { get; set; }
    public bool HasProjector { get; set; }
    public bool HasComputers { get; set; }
    public bool HasWhiteboard { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = "";
    public double UtilizationPct { get; set; }
    public int ScheduledSessions { get; set; }
    public string CurrentScope { get; set; } = "";
    public string? ConflictExplanation { get; set; }
    public DateTime SelectedDate { get; set; }

    public List<TimetableUsageItemVm> TimetableUsages { get; set; } = new();
    public List<ProgramUsageItemVm> ProgramUsages { get; set; } = new();
    public List<SessionUsageItemVm> SessionUsages { get; set; } = new();

    public RoomAvailabilityGridVm? AvailabilityGrid { get; set; }
    public CreateReservationVm ReservationOptions { get; set; } = new();
    public RoomOverlapDiagnosisVm? OverlapDiagnosis { get; set; }
}

public class TimetableUsageItemVm
{
    public int TimetableId { get; set; }
    public string TimetableName { get; set; } = "";
    public string Status { get; set; } = "";
    public string ProgramName { get; set; } = "";
    public string SemesterName { get; set; } = "";
    public int? StudyYear { get; set; }
    public int SessionsCount { get; set; }
    public int DistinctUsedSlots { get; set; }
    public bool HasOverlap { get; set; }
    public bool CanViewTimetable { get; set; }
}

public class ProgramUsageItemVm
{
    public string ProgramName { get; set; } = "";
    public int? StudyYear { get; set; }
    public int SessionsCount { get; set; }
    public int CoursesCount { get; set; }
    public int GroupsCount { get; set; }
    public int TimetablesCount { get; set; }
}

public class SessionUsageItemVm
{
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string SessionType { get; set; } = "";
    public string GroupName { get; set; } = "";
    public string InstructorName { get; set; } = "";
    public int Day { get; set; }
    public string TimeSlotText { get; set; } = "";
    public string TimetableName { get; set; } = "";
    public string TimetableStatus { get; set; } = "";
}

public class RoomOverlapDiagnosisVm
{
    public int RoomId { get; set; }
    public string RoomCode { get; set; } = "";
    public int TotalOverlappingSlots { get; set; }
    public int AffectedTimetablesCount { get; set; }
    public int GeneratedTimetablesCount { get; set; }
    public int PublishedTimetablesCount { get; set; }
    public List<RoomOverlapSlotVm> Slots { get; set; } = new();
}

public class RoomOverlapSlotVm
{
    public int DayOfWeek { get; set; }
    public string TimeSlotLabel { get; set; } = "";
    public TimeSpan? StartTime { get; set; }
    public TimeSpan? EndTime { get; set; }
    public int OverlapCount { get; set; }
    public List<RoomOverlapEntryVm> Entries { get; set; } = new();
}

public class RoomOverlapEntryVm
{
    public int TimetableId { get; set; }
    public string TimetableName { get; set; } = "";
    public string TimetableStatus { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string DisplayGroupName { get; set; } = "";
    public string? MainGroupName { get; set; }
    public string InstructorName { get; set; } = "";
    public string SessionType { get; set; } = "";
    public string RecommendedAction { get; set; } = "";
    public string DetailsUrl { get; set; } = "";
}
