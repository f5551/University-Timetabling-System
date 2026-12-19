using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class ActivityLogService : IActivityLogService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<ActivityLogService> _logger;

    public ActivityLogService(AppDbContext context, IHttpContextAccessor httpContextAccessor, ILogger<ActivityLogService> logger)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task LogAsync(string action, string category, string entityName, int? entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null)
    {
        try
        {
            var user = _httpContextAccessor.HttpContext?.User;
            int? userId = null;
            
            var nameIdentifier = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(nameIdentifier, out int id))
            {
                userId = id;
            }

            var username = user?.Identity?.Name ?? user?.FindFirst("name")?.Value ?? "Unknown";
            var userRole = user?.FindFirst(ClaimTypes.Role)?.Value ?? user?.FindFirst("role")?.Value ?? "Unknown";

            var ipAddress = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();
            var userAgent = _httpContextAccessor.HttpContext?.Request?.Headers["User-Agent"].ToString();

            var log = new ActivityLog
            {
                UserId = userId,
                Username = username,
                UserRole = userRole,
                Action = action,
                Category = category,
                EntityName = entityName,
                EntityId = entityId,
                EntityDisplayName = entityDisplayName,
                Description = description,
                OldValues = oldValues != null ? JsonSerializer.Serialize(oldValues, new JsonSerializerOptions { ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles }) : null,
                NewValues = newValues != null ? JsonSerializer.Serialize(newValues, new JsonSerializerOptions { ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles }) : null,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                CreatedAt = DateTime.UtcNow
            };

            _context.ActivityLogs.Add(log);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                _context.Entry(log).State = EntityState.Detached;
                throw;
            }
        }
        catch (Exception ex)
        {
            // Do not block main thread or fail request if logging fails
            _logger.LogError(ex, "[Audit Log Error] Failed to write activity log.");
        }
    }

    public Task LogCreateAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? newValues = null)
    {
        return LogAsync($"{category}.Create", category, entityName, entityId, entityDisplayName, description, null, newValues);
    }

    public Task LogUpdateAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null)
    {
        return LogAsync($"{category}.Update", category, entityName, entityId, entityDisplayName, description, oldValues, newValues);
    }

    public Task LogDeleteAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null)
    {
        return LogAsync($"{category}.Delete", category, entityName, entityId, entityDisplayName, description, oldValues, null);
    }

    public Task LogToggleAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null)
    {
        return LogAsync($"{category}.ToggleActive", category, entityName, entityId, entityDisplayName, description, oldValues, newValues);
    }

    public Task LogUnlinkAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null)
    {
        return LogAsync($"{category}.UnlinkData", category, entityName, entityId, entityDisplayName, description, oldValues, newValues);
    }

    public Task LogTimetableActionAsync(string action, string? entityDisplayName, string description)
    {
        return LogAsync(action, "Timetables", "Timetable", null, entityDisplayName, description);
    }

    public Task LogPermissionChangeAsync(string description, object? oldValues = null, object? newValues = null)
    {
        return LogAsync("Users.UpdatePermissions", "Users", "User", null, null, description, oldValues, newValues);
    }

    public async Task DeleteOldLogsAsync(int daysToKeep)
    {
        var cutoff = DateTime.UtcNow.AddDays(-daysToKeep);
        var oldLogs = await _context.ActivityLogs.Where(l => l.CreatedAt < cutoff).ToListAsync();
        if (oldLogs.Any())
        {
            _context.ActivityLogs.RemoveRange(oldLogs);
            await _context.SaveChangesAsync();
        }
    }
}
