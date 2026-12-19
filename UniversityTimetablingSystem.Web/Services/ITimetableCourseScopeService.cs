namespace UniversityTimetablingSystem.Web.Services;

using System.Collections.Generic;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Web.ViewModels;

public interface ITimetableCourseScopeService
{
    Task<CourseScopeResult> GetScopedCoursesAsync(int programId, int studyYear, int semesterId, List<int> selectedGroupIds, int? timetableId = null);
}
