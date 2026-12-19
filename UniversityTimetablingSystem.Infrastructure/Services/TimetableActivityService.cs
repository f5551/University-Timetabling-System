using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class TimetableActivityService : ITimetableActivityService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<TimetableActivityService> _logger;

    public TimetableActivityService(AppDbContext context, IHttpContextAccessor httpContextAccessor, ILogger<TimetableActivityService> logger)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task LogAsync(int timetableId, string action, string title, string description, string? oldValues = null, string? newValues = null)
    {
        try
        {
            var user = _httpContextAccessor.HttpContext?.User;
            int? userId = null;
            string? username = null;
            string? userRole = null;
            string? ipAddress = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();

            if (user != null && user.Identity != null && user.Identity.IsAuthenticated)
            {
                var idClaim = user.FindFirst(ClaimTypes.NameIdentifier);
                if (idClaim != null && int.TryParse(idClaim.Value, out int parsedId))
                {
                    userId = parsedId;
                }
                username = user.Identity.Name;
                var roleClaim = user.FindFirst(ClaimTypes.Role);
                if (roleClaim != null)
                {
                    userRole = roleClaim.Value;
                }
            }

            var log = new ActivityLog
            {
                UserId = userId,
                Username = username,
                UserRole = userRole,
                Action = action,
                Category = "TimetableActivity",
                EntityName = "Timetable",
                EntityId = timetableId,
                EntityDisplayName = title, // Title mapped to EntityDisplayName for simplicity in ActivityLog schema
                Description = description,
                OldValues = oldValues,
                NewValues = newValues,
                IpAddress = ipAddress,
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
            // Do not break the main operation if logging fails
            _logger.LogError(ex, "Failed to log timetable activity for TimetableId {TimetableId}, Action: {Action}", timetableId, action);
        }
    }

    public async Task<List<ActivityLog>> GetForTimetableAsync(int timetableId)
    {
        return await _context.ActivityLogs
            .AsNoTracking()
            .Where(a => a.EntityName == "Timetable" && a.EntityId == timetableId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();
    }
}
