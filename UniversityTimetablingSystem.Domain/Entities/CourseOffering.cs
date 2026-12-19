using System.Collections.Generic;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Entities;

public class CourseOffering
{
    public Course Course { get; set; } = null!;
    public int? PlanItemId { get; set; }
    public int? StudyYear { get; set; }
    public int LectureHours { get; set; }
    public int TutorialHours { get; set; }
    public int PracticalHours { get; set; }
    public RoomType? TheoryRoomType { get; set; }
    public RoomType? PracticalRoomType { get; set; }
    public List<int> EffectiveGroupIds { get; set; } = new List<int>();
}
