using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Web.Services;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator,AcademicCoordinator,QualityOfficer")]
public class TimetableIntegrityApiController : Controller
{
    private readonly ITimetableIntegrityScannerService _scannerService;
    private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

    public TimetableIntegrityApiController(ITimetableIntegrityScannerService scannerService, Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        _scannerService = scannerService;
        _configuration = configuration;
    }

    private bool IsScannerEnabled => _configuration.GetValue<bool>("Features:EnableTimetableHealthScanner");

    [HttpGet]
    [Route("Timetables/GetIndexHealthSummary")]
    public async Task<IActionResult> GetIndexHealthSummary([FromQuery] TimetableIndexFilterVm filter)
    {
        if (!IsScannerEnabled) return BadRequest("Timetable Health Scanner is temporarily disabled.");
        var summary = await _scannerService.GetIndexHealthSummaryAsync(filter);
        return Json(summary);
    }

    [HttpPost]
    [Route("Timetables/RunIntegrityCheck")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunIntegrityCheck([FromBody] TimetableIndexFilterVm filter)
    {
        if (!IsScannerEnabled) return BadRequest("Timetable Health Scanner is temporarily disabled.");
        var result = await _scannerService.ScanVisibleTimetablesAsync(filter);
        return Json(result);
    }

    [HttpGet]
    [Route("Timetables/GetTimetableIdsToScan")]
    public async Task<IActionResult> GetTimetableIdsToScan([FromQuery] TimetableIndexFilterVm filter, [FromQuery] bool forceFullRescan = false)
    {
        if (!IsScannerEnabled) return BadRequest("Timetable Health Scanner is temporarily disabled.");
        var ids = await _scannerService.GetTimetableIdsToScanAsync(filter, forceFullRescan);
        return Json(ids);
    }

    [HttpGet]
    [Route("Timetables/GetIntegrityDetails")]
    public async Task<IActionResult> GetIntegrityDetails(int id)
    {
        if (!IsScannerEnabled) return BadRequest("Timetable Health Scanner is temporarily disabled.");
        var result = await _scannerService.GetTimetableHealthDetailsAsync(id);
        return PartialView("_IntegrityDetailsModal", result);
    }

    [HttpPost]
    [Route("Timetables/RecalculateTimetableHealth/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecalculateTimetableHealth(int id)
    {
        if (!IsScannerEnabled) return BadRequest("Timetable Health Scanner is temporarily disabled.");
        var result = await _scannerService.ScanTimetableAsync(id);
        return Json(result);
    }
}
