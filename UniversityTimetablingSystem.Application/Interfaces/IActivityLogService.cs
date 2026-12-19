using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Application.Interfaces;

public interface IActivityLogService
{
    Task LogAsync(string action, string category, string entityName, int? entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null);
    
    Task LogCreateAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? newValues = null);
    
    Task LogUpdateAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null);
    
    Task LogDeleteAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null);
    
    Task LogToggleAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null);
    
    Task LogUnlinkAsync(string category, string entityName, int entityId, string? entityDisplayName, string description, object? oldValues = null, object? newValues = null);
    
    Task LogTimetableActionAsync(string action, string? entityDisplayName, string description);
    
    Task LogPermissionChangeAsync(string description, object? oldValues = null, object? newValues = null);

    Task DeleteOldLogsAsync(int daysToKeep);
}
