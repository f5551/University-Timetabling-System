using System.Collections.Generic;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Application.DTOs.Dashboard;

namespace UniversityTimetablingSystem.Application.Interfaces;

public interface IRoleDashboardService
{
    Task<DashboardIndexDto> GetDashboardAsync(int userId, IEnumerable<string> roles, string userName);
    Task<AdminDashboardSummaryDto> GetAdminDashboardAsync(int userId);
    Task<AcademicCoordinatorDashboardDto> GetAcademicCoordinatorDashboardAsync(int userId);
    Task<ApprovalReviewerDashboardDto> GetApprovalReviewerDashboardAsync(int userId, IEnumerable<string> roles);
    Task<ProgramOfficerDashboardDto> GetProgramOfficerDashboardAsync(int userId);
    Task<InstructorDashboardDto> GetInstructorDashboardAsync(int userId);
    Task<ViewerDashboardDto> GetViewerDashboardAsync(int userId);
}
