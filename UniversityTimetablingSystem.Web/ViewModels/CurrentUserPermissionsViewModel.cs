using System.Security.Claims;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class CurrentUserPermissionsViewModel
{
    public bool IsAdmin { get; set; }
    public bool IsAcademicCoordinator { get; set; }
    public bool IsHeadOfDepartment { get; set; }
    public bool IsQualityOfficer { get; set; }
    public bool IsDean { get; set; }
    public bool IsInstructor { get; set; }

    public bool CanViewTimetablesMenu { get; set; }
    public bool CanViewConfigurationMenu { get; set; }
    public bool CanViewDashboard { get; set; }
    public bool CanManageTimetables { get; set; }
    public bool CanManageConfiguration { get; set; }
    public bool CanManageSystem { get; set; }
    public bool CanViewApprovalQueue { get; set; }
    public bool CanApprove { get; set; }
    public bool CanViewReports { get; set; }

    public static string NormalizeRole(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName)) return "";
        return roleName.Replace(" ", "").Trim();
    }

    public static CurrentUserPermissionsViewModel FromPrincipal(ClaimsPrincipal user)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return new CurrentUserPermissionsViewModel();

        var roles = user.FindAll(ClaimTypes.Role).Select(c => NormalizeRole(c.Value)).ToList();

        var perms = new CurrentUserPermissionsViewModel
        {
            IsAdmin = roles.Contains(UserRole.SystemAdministrator.ToString()),
            IsAcademicCoordinator = roles.Contains(UserRole.AcademicCoordinator.ToString()),
            IsHeadOfDepartment = roles.Contains(UserRole.HeadOfDepartment.ToString()),
            IsQualityOfficer = roles.Contains(UserRole.QualityOfficer.ToString()),
            IsDean = roles.Contains(UserRole.DeanOfFaculty.ToString()) || roles.Contains("Dean"),
            IsInstructor = roles.Contains(UserRole.Instructor.ToString())
        };

        perms.CanViewDashboard = perms.IsAdmin || perms.IsAcademicCoordinator || perms.IsHeadOfDepartment || perms.IsDean;
        perms.CanManageTimetables = perms.IsAdmin || perms.IsAcademicCoordinator;
        perms.CanManageConfiguration = perms.IsAdmin || perms.IsAcademicCoordinator;
        perms.CanViewTimetablesMenu = perms.IsAdmin || perms.IsAcademicCoordinator || perms.IsHeadOfDepartment || perms.IsDean;
        perms.CanViewConfigurationMenu = perms.IsAdmin || perms.IsAcademicCoordinator || perms.IsHeadOfDepartment || perms.IsDean;
        perms.CanManageSystem = perms.IsAdmin;
        perms.CanViewApprovalQueue = perms.IsHeadOfDepartment || perms.IsQualityOfficer || perms.IsDean || perms.IsAdmin || perms.IsAcademicCoordinator;
        perms.CanApprove = perms.IsHeadOfDepartment || perms.IsQualityOfficer || perms.IsDean;
        perms.CanViewReports = true; // All internal roles can view some level of reports

        return perms;
    }
}
