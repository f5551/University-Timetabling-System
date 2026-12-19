using System.Collections.Generic;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Application.Interfaces
{
    public class InstructorAssignmentLoadSummary
    {
        public int AssignedCoursesCount { get; set; }
        public int ScheduledSessionsCount { get; set; }
        public int WeeklyHours { get; set; }
        public int MaxHoursPerWeek { get; set; }
    }

    public interface IInstructorAssignmentService
    {
        Task<List<Course>> GetOfficialAssignedCoursesAsync(int instructorId, int? semesterId = null);
        Task<List<Course>> GetInstructorCourseSelectionsAsync(int instructorId, int? semesterId = null);
        Task<List<Course>> GetScheduledCoursesAsync(int instructorId, int? semesterId = null);
        Task<InstructorAssignmentLoadSummary> GetInstructorLoadSummaryAsync(int instructorId, int? semesterId = null);
    }
}
