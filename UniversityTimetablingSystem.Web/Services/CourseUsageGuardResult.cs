using System.Collections.Generic;

namespace UniversityTimetablingSystem.Web.Services
{
    public class CourseUsageGuardResult
    {
        public bool CanProceed { get; set; } = true;
        public string BlockingReason { get; set; } = string.Empty;
        
        public List<string> BlockingTimetables { get; set; } = new List<string>();
        
        public int BlockingScheduleEntries { get; set; } = 0;
        public int BlockingUnscheduledSessions { get; set; } = 0;
        public int BlockingLabSubgroups { get; set; } = 0;
        public int BlockingConflicts { get; set; } = 0;
    }
}
