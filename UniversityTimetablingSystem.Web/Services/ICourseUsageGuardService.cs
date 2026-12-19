using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Web.Services
{
    public interface ICourseUsageGuardService
    {
        Task<CourseUsageGuardResult> CanDeleteCourseAsync(int courseId);
        Task<CourseUsageGuardResult> CanUnassignCourseAsync(int courseId);
        Task<CourseUsageGuardResult> CanRemoveProgramPlanItemAsync(int planItemId);
        Task<CourseUsageGuardResult> GetCourseUsageSummaryAsync(int courseId, bool checkAllTimetables = false);
        Task<System.Collections.Generic.List<int>> GetLockedProgramIdsForCourseAsync(int courseId);
    }
}
