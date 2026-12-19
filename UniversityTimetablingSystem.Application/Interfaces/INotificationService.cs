using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Application.Interfaces;

public interface INotificationService
{
    Task CreateAsync(int userId, string title, string? message, string? type, string? entityType, int? entityId, string? url, string? priority, string? iconClass = null);
    Task CreateForUsersAsync(IEnumerable<int> userIds, string title, string? message, string? type, string? entityType, int? entityId, string? url, string? priority, string? iconClass = null);
    Task<int> GetUnreadCountAsync(int userId);
    Task<List<Notification>> GetRecentAsync(int userId, int take = 10);
    Task<List<Notification>> GetAllAsync(int userId, string filter = "all");
    Task MarkAsReadAsync(int notificationId, int userId);
    Task MarkAllAsReadAsync(int userId);
    Task MarkRelatedAsReadAsync(int userId, string entityType, int entityId, string? type = null);
}
