using System.Collections.Generic;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Services
{
    public interface ITimetableCoursePreviewService
    {
        Task<CourseLoadPreviewResponse> GetCourseLoadPreviewAsync(int programId, int studyYear, int semesterId, List<int> selectedGroupIds);
    }
}