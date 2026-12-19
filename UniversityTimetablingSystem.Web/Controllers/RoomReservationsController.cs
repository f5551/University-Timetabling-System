using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Services;
using UniversityTimetablingSystem.Web.Services.Interfaces;
using UniversityTimetablingSystem.Web.ViewModels.Rooms;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class RoomReservationsController : Controller
{
    private readonly IRoomAvailabilityService _availabilityService;
    private readonly IPermissionService _permissionService;

    public RoomReservationsController(IRoomAvailabilityService availabilityService, IPermissionService permissionService)
    {
        _availabilityService = availabilityService;
        _permissionService = permissionService;
    }

    private async Task<bool> HasReservePermissionAsync()
    {
        if (User.IsInRole(nameof(UserRole.SystemAdministrator)))
            return true;

        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid))
            return false;

        return await _permissionService.HasPermissionAsync(uid, "Rooms.Reserve") ||
               await _permissionService.HasPermissionAsync(uid, "Rooms.Edit");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromBody] CreateReservationVm model)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { success = false, message = "Invalid reservation data." });

        if (!await HasReservePermissionAsync())
            return StatusCode(403, new { success = false, message = "You do not have permission to reserve rooms." });

        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        string userName = User.Identity?.Name ?? "";

        var result = await _availabilityService.CreateSingleReservationAsync(model, userId, userName);
        
        if (result.Success)
            return Ok(new { message = result.Message, reservationId = result.ReservationId });
        else
            return BadRequest(new { message = result.Message });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, [FromBody] CancelReservationDto? dto)
    {
        if (!await HasReservePermissionAsync())
            return StatusCode(403, new { success = false, message = "You do not have permission to reserve rooms." });

        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

        var result = await _availabilityService.CancelReservationAsync(id, userId, dto?.Reason ?? string.Empty);
        
        if (result.Success)
            return Ok(new { message = result.Message });
        else
            return BadRequest(new { message = result.Message });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var details = await _availabilityService.GetReservationDetailsAsync(id);
        if (details == null) return NotFound();

        return Json(details);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewRecurring([FromBody] PreviewRecurringRequestVm model)
    {
        if (!ModelState.IsValid) return BadRequest(new { success = false, message = "Invalid preview data." });
        if (!await HasReservePermissionAsync()) 
            return StatusCode(403, new { success = false, message = "You do not have permission to reserve rooms." });

        var result = await _availabilityService.PreviewRecurringAsync(model);
        return Ok(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyRecurring([FromBody] ApplyRecurringRequestVm model)
    {
        if (!ModelState.IsValid) return BadRequest(new { success = false, message = "Invalid plan data." });
        if (!await HasReservePermissionAsync()) 
            return StatusCode(403, new { success = false, message = "You do not have permission to reserve rooms." });

        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        string userName = User.Identity?.Name ?? "";

        var result = await _availabilityService.ApplyRecurringAsync(model, userId, userName);
        
        if (result.Success)
            return Ok(new { success = true, message = result.Message });
            
        return BadRequest(new { success = false, message = result.Message });
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [FromBody] UpdateReservationDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(new { success = false, message = "Invalid data." });
        if (!await HasReservePermissionAsync())
            return StatusCode(403, new { success = false, message = "You do not have permission to manage reservations." });

        string userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var result = await _availabilityService.UpdateReservationAsync(id, dto, userId);

        if (result.Success)
            return Ok(new { success = true, message = result.Message });
        
        return BadRequest(new { success = false, message = result.Message });
    }

    [HttpGet]
    public async Task<IActionResult> ListByDate(System.DateTime date)
    {
        var list = await _availabilityService.GetReservationsForDateAsync(date);
        return Json(new { success = true, data = list });
    }
}

public class CancelReservationDto
{
    public string Reason { get; set; } = string.Empty;
}
