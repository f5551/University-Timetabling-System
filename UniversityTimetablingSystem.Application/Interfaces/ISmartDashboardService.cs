using System.Collections.Generic;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Application.DTOs.Dashboard;

namespace UniversityTimetablingSystem.Application.Interfaces;

public interface ISmartDashboardService
{
    Task<SmartDashboardVm> GetDashboardAsync(
        int userId, 
        IEnumerable<string> roles, 
        string userName,
        SmartDashboardFilterVm filter);

    Task<List<DashboardDropdownItemVm>> GetDepartmentsByCollegeAsync(int collegeId);
    Task<List<DashboardDropdownItemVm>> GetProgramsByDepartmentAsync(int departmentId);

    Task<DashboardDataHealthDetailVm> GetDataHealthDetailsAsync(string issueType, SmartDashboardFilterVm filter);
    Task<List<DashboardUnscheduledSessionDetailVm>> GetUnscheduledSessionsDetailsAsync(SmartDashboardFilterVm filter);
    Task<List<DashboardGeneratedTimetableVm>> GetGeneratedTimetablesDetailsAsync(SmartDashboardFilterVm filter);
}
