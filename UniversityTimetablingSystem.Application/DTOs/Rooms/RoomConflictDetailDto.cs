using System;

namespace UniversityTimetablingSystem.Application.DTOs.Rooms
{
    public class RoomConflictDetailDto
    {
        public int Day { get; set; }
        public string DayName { get; set; } = string.Empty;
        public int TimeSlotId { get; set; }
        public string TimeSlotName { get; set; } = string.Empty;
        
        public int Timetable1Id { get; set; }
        public string Timetable1Name { get; set; } = string.Empty;
        public string Course1 { get; set; } = string.Empty;
        public string Instructor1 { get; set; } = string.Empty;
        public string Group1 { get; set; } = string.Empty;
        public string Timetable1Status { get; set; } = string.Empty;

        public int Timetable2Id { get; set; }
        public string Timetable2Name { get; set; } = string.Empty;
        public string Course2 { get; set; } = string.Empty;
        public string Instructor2 { get; set; } = string.Empty;
        public string Group2 { get; set; } = string.Empty;
        public string Timetable2Status { get; set; } = string.Empty;

        public string ConflictType { get; set; } = string.Empty;
    }
}
