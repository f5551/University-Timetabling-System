using Microsoft.AspNetCore.Mvc;
using UniversityTimetablingSystem.Web.Services;
using UniversityTimetablingSystem.Web.ViewModels.Reports;
using Microsoft.AspNetCore.Authorization;
using UniversityTimetablingSystem.Infrastructure.Services;
using System.Security.Claims;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class ReportsController : Controller
{
    private readonly IReportsService _reportsSvc;
    private readonly IPermissionService _permissionSvc;

    public ReportsController(IReportsService reportsSvc, IPermissionService permissionSvc)
    {
        _reportsSvc = reportsSvc;
        _permissionSvc = permissionSvc;
    }

    private async Task<bool> CheckPermission()
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(uidStr, out int uid))
        {
            return await _permissionSvc.HasPermissionAsync(uid, "Reports.View") || 
                   await _permissionSvc.HasPermissionAsync(uid, "Timetables.View");
        }
        return false;
    }

    public async Task<IActionResult> Index()
    {
        if (!await CheckPermission()) return Forbid();
        return View();
    }

    public async Task<IActionResult> ProgramCourseAssignments(ProgramCourseAssignmentReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetProgramCourseAssignmentsAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> ProgramReadiness(ProgramReadinessReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetProgramReadinessAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> CoursesByProgram(CoursesByProgramReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetCoursesByProgramAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> InstructorAssignments(InstructorAssignmentsReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetInstructorAssignmentsAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> InstructorWorkload(InstructorWorkloadReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetInstructorWorkloadAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> RoomUtilization(RoomUtilizationReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetRoomUtilizationAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> StudentGroupLoad(StudentGroupLoadReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetStudentGroupLoadAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> UnscheduledSessions(UnscheduledSessionsReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetUnscheduledSessionsAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> Conflicts(ConflictsReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetConflictsAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> TimetableQuality(TimetableQualityReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        var model = await _reportsSvc.GetTimetableQualityAsync(filter);
        return View(model);
    }

    public async Task<IActionResult> PracticalCapacityAudit(PracticalCapacityAuditReportVm filter)
    {
        if (!await CheckPermission()) return Forbid();
        
        var vm = filter ?? new PracticalCapacityAuditReportVm();

        // Default scope
        if (string.IsNullOrWhiteSpace(vm.Scope))
            vm.Scope = "ActiveResourceHolding";

        // Populate dropdowns always before returning View
        await _reportsSvc.PopulatePracticalCapacityAuditLookupsAsync(vm);

        // Default semester if none selected
        if (!vm.SemesterId.HasValue && vm.Semesters.Any())
        {
            if (int.TryParse(vm.Semesters.First().Value, out int sId))
            {
                vm.SemesterId = sId;
            }
        }

        // Run audit if there is a SemesterId
        if (vm.SemesterId.HasValue)
        {
            vm = await _reportsSvc.GetPracticalCapacityAuditAsync(vm);
        }

        return View(vm);
    }
}
