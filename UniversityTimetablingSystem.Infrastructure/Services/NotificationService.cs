using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;

    public NotificationService(AppDbContext db)
    {
        _db = db;
    }

    public async Task CreateAsync(int userId, string title, string? message, string? type, string? entityType, int? entityId, string? url, string? priority, string? iconClass = null)
    {
        var notification = new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            EntityType = entityType,
            EntityId = entityId,
            LinkUrl = url,
            Priority = priority,
            IconClass = iconClass,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync();
    }

    public async Task CreateForUsersAsync(IEnumerable<int> userIds, string title, string? message, string? type, string? entityType, int? entityId, string? url, string? priority, string? iconClass = null)
    {
        var distinctIds = userIds.Distinct().ToList();
        if (!distinctIds.Any()) return;

        var notifications = distinctIds.Select(uid => new Notification
        {
            UserId = uid,
            Title = title,
            Message = message,
            Type = type,
            EntityType = entityType,
            EntityId = entityId,
            LinkUrl = url,
            Priority = priority,
            IconClass = iconClass,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        }).ToList();

        _db.Notifications.AddRange(notifications);
        await _db.SaveChangesAsync();
    }

    public async Task<int> GetUnreadCountAsync(int userId)
    {
        return await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId && !n.IsRead)
            .CountAsync();
    }

    public async Task<List<Notification>> GetRecentAsync(int userId, int take = 10)
    {
        return await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .ToListAsync();
    }

    public async Task<List<Notification>> GetAllAsync(int userId, string filter = "all")
    {
        var query = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        
        if (filter == "unread")
            query = query.Where(n => !n.IsRead);
        else if (filter == "approval")
            query = query.Where(n => n.Type != null && n.Type.StartsWith("Approval"));
        else if (filter == "system")
            query = query.Where(n => n.Type != null && !n.Type.StartsWith("Approval"));

        return await query.OrderByDescending(n => n.CreatedAt).ToListAsync();
    }

    public async Task MarkAsReadAsync(int notificationId, int userId)
    {
        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);
        if (notification != null && !notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }

    public async Task MarkAllAsReadAsync(int userId)
    {
        var unread = await _db.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
        if (unread.Any())
        {
            var now = DateTime.UtcNow;
            foreach (var n in unread)
            {
                n.IsRead = true;
                n.ReadAtUtc = now;
            }
            await _db.SaveChangesAsync();
        }
    }

    public async Task MarkRelatedAsReadAsync(int userId, string entityType, int entityId, string? type = null)
    {
        var query = _db.Notifications.Where(n => n.UserId == userId && !n.IsRead && n.EntityType == entityType && n.EntityId == entityId);
        if (!string.IsNullOrEmpty(type))
        {
            query = query.Where(n => n.Type == type);
        }

        var related = await query.ToListAsync();
        if (related.Any())
        {
            var now = DateTime.UtcNow;
            foreach (var n in related)
            {
                n.IsRead = true;
                n.ReadAtUtc = now;
            }
            await _db.SaveChangesAsync();
        }
    }
}
