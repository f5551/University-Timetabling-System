using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Application.DTOs.Dashboard;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,HeadOfDepartment,DeanOfFaculty")]
public class DashboardController : Controller
{
    private readonly IRoleDashboardService _dashboard;
    private readonly ISmartDashboardService _smartDashboard;
    private readonly UniversityTimetablingSystem.Infrastructure.Data.AppDbContext _db;

    public DashboardController(IRoleDashboardService dashboard, ISmartDashboardService smartDashboard, UniversityTimetablingSystem.Infrastructure.Data.AppDbContext db)
    {
        _dashboard = dashboard;
        _smartDashboard = smartDashboard;
        _db = db;
    }

    private async Task<int> ApplyUserScopeAsync(SmartDashboardFilterVm filter)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        int uid = int.TryParse(uidStr, out var parsedUid) ? parsedUid : 0;

        var userPerms = UniversityTimetablingSystem.Web.ViewModels.CurrentUserPermissionsViewModel.FromPrincipal(User);
        var dbUser = uid > 0 ? await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uid) : null;

        if (userPerms.IsHeadOfDepartment && !userPerms.IsAdmin && !userPerms.IsAcademicCoordinator)
        {
            filter.CollegeId = dbUser?.CollegeId;
            filter.DepartmentId = dbUser?.DepartmentId;
        }
        else if (userPerms.IsDean && !userPerms.IsAdmin && !userPerms.IsAcademicCoordinator)
        {
            filter.CollegeId = dbUser?.CollegeId;
        }

        return uid;
    }

    public async Task<IActionResult> Index(SmartDashboardFilterVm filter)
    {
        int uid = await ApplyUserScopeAsync(filter);

        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        var userName = User.Identity?.Name ?? "User";

        var oldDto = await _dashboard.GetDashboardAsync(uid, roles, userName);
        
        var smartDto = await _smartDashboard.GetDashboardAsync(uid, roles, userName, filter);
        smartDto.OldDashboardDto = oldDto;

        return View(smartDto);
    }

    [HttpGet]
    public async Task<IActionResult> GetDepartmentsByCollege(int collegeId)
    {
        var depts = await _smartDashboard.GetDepartmentsByCollegeAsync(collegeId);
        return Json(depts);
    }

    [HttpGet]
    public async Task<IActionResult> GetProgramsByDepartment(int departmentId)
    {
        var progs = await _smartDashboard.GetProgramsByDepartmentAsync(departmentId);
        return Json(progs);
    }

    [HttpGet]
    public async Task<IActionResult> GetDataHealthDetails(string issueType, [FromQuery] SmartDashboardFilterVm filter)
    {
        await ApplyUserScopeAsync(filter);
        var vm = await _smartDashboard.GetDataHealthDetailsAsync(issueType, filter);
        return PartialView("Partials/_DataHealthDetails", vm);
    }

    [HttpGet]
    public async Task<IActionResult> GetUnscheduledSessionsDetails([FromQuery] SmartDashboardFilterVm filter)
    {
        await ApplyUserScopeAsync(filter);
        var vm = await _smartDashboard.GetUnscheduledSessionsDetailsAsync(filter);
        return PartialView("Partials/_UnscheduledSessionsDetails", vm);
    }

    [HttpGet]
    public async Task<IActionResult> GetGeneratedTimetablesDetails([FromQuery] SmartDashboardFilterVm filter)
    {
        await ApplyUserScopeAsync(filter);
        var vm = await _smartDashboard.GetGeneratedTimetablesDetailsAsync(filter);
        return PartialView("Partials/_GeneratedTimetablesDetails", vm);
    }
}
