using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    private int GetCurrentUserId()
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(idStr, out var id) ? id : 0;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string filter = "all")
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Forbid();

        var notifications = await _notificationService.GetAllAsync(userId, filter);
        ViewBag.Filter = filter;

        return View(notifications);
    }

    [HttpGet("api/Notifications/Recent")]
    public async Task<IActionResult> GetRecent()
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        var unreadCount = await _notificationService.GetUnreadCountAsync(userId);
        var recent = await _notificationService.GetRecentAsync(userId, 10);

        return Json(new
        {
            unreadCount,
            items = recent.Select(n => new
            {
                n.Id,
                n.Title,
                n.Message,
                n.Type,
                n.LinkUrl,
                n.IconClass,
                n.Priority,
                n.IsRead,
                CreatedAtStr = n.CreatedAt.ToString("o")
            })
        });
    }

    [HttpGet("api/Notifications/UnreadCount")]
    public async Task<IActionResult> GetUnreadCount()
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        var count = await _notificationService.GetUnreadCountAsync(userId);
        return Json(new { count });
    }

    [HttpPost("api/Notifications/MarkAsRead/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(int id)
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        await _notificationService.MarkAsReadAsync(id, userId);

        return Json(new { success = true });
    }

    [HttpPost("api/Notifications/MarkAllAsRead")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead()
    {
        var userId = GetCurrentUserId();
        if (userId == 0) return Unauthorized();

        await _notificationService.MarkAllAsReadAsync(userId);

        return Json(new { success = true });
    }
}
