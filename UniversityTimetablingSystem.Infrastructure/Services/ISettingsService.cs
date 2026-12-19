using System.Collections.Generic;
using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public interface ISettingsService
{
    Task<string?> GetAsync(string key);
    Task<bool> GetBooleanAsync(string key, bool defaultValue = false);
    Task<int> GetIntAsync(string key, int defaultValue = 0);
    Task<Dictionary<string, string>> GetGroupAsync(string group);
    Task SetAsync(string key, string? value, string? dataType = null, string? group = null, string? description = null, bool isSensitive = false);
    Task SetGroupAsync(string group, Dictionary<string, string> values);
}
