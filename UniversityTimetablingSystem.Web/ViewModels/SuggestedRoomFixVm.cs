namespace UniversityTimetablingSystem.Web.ViewModels;

public class SuggestedRoomFixVm
{
    public int ScheduleEntryId { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public string CourseCode { get; set; } = string.Empty;
    public string CurrentRoomName { get; set; } = string.Empty;
    
    public int SuggestedRoomId { get; set; }
    public string SuggestedRoomName { get; set; } = string.Empty;
    public string SuggestedRoomType { get; set; } = string.Empty;
    public int SuggestedRoomCapacity { get; set; }
    
    public string Reason { get; set; } = string.Empty;
    public bool IsSafeCandidate { get; set; }
}
