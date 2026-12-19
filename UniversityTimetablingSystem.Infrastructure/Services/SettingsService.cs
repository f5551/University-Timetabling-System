using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class SettingsService : ISettingsService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public SettingsService(AppDbContext context, IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    private int? GetCurrentUserId()
    {
        var claim = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier);
        if (claim != null && int.TryParse(claim.Value, out int id))
            return id;
        return null;
    }

    public async Task<string?> GetAsync(string key)
    {
        var setting = await _context.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key);
        return setting?.Value;
    }

    public async Task<bool> GetBooleanAsync(string key, bool defaultValue = false)
    {
        var val = await GetAsync(key);
        if (string.IsNullOrEmpty(val)) return defaultValue;
        if (bool.TryParse(val, out bool result)) return result;
        if (val == "1") return true;
        if (val == "0") return false;
        return defaultValue;
    }

    public async Task<int> GetIntAsync(string key, int defaultValue = 0)
    {
        var val = await GetAsync(key);
        if (string.IsNullOrEmpty(val)) return defaultValue;
        if (int.TryParse(val, out int result)) return result;
        return defaultValue;
    }

    public async Task<Dictionary<string, string>> GetGroupAsync(string group)
    {
        var settings = await _context.SystemSettings
            .AsNoTracking()
            .Where(s => s.SettingGroup == group)
            .ToListAsync();
            
        return settings.ToDictionary(s => s.Key, s => s.Value ?? string.Empty);
    }

    public async Task SetAsync(string key, string? value, string? dataType = null, string? group = null, string? description = null, bool isSensitive = false)
    {
        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == key);
        var uid = GetCurrentUserId();
        
        if (setting == null)
        {
            setting = new SystemSetting
            {
                Key = key,
                Value = value,
                DataType = dataType,
                SettingGroup = group,
                Description = description,
                IsSensitive = isSensitive,
                UpdatedAtUtc = DateTime.UtcNow,
                UpdatedByUserId = uid
            };
            _context.SystemSettings.Add(setting);
        }
        else
        {
            setting.Value = value;
            setting.UpdatedAtUtc = DateTime.UtcNow;
            setting.UpdatedByUserId = uid;
            
            if (dataType != null) setting.DataType = dataType;
            if (group != null) setting.SettingGroup = group;
            if (description != null) setting.Description = description;
            if (isSensitive) setting.IsSensitive = true;
            
            _context.SystemSettings.Update(setting);
        }
        
        await _context.SaveChangesAsync();
    }

    public async Task SetGroupAsync(string group, Dictionary<string, string> values)
    {
        var uid = GetCurrentUserId();
        var existingKeys = values.Keys.ToList();
        
        var existingSettings = await _context.SystemSettings
            .Where(s => existingKeys.Contains(s.Key))
            .ToListAsync();
            
        foreach (var kvp in values)
        {
            var setting = existingSettings.FirstOrDefault(s => s.Key == kvp.Key);
            if (setting == null)
            {
                _context.SystemSettings.Add(new SystemSetting
                {
                    Key = kvp.Key,
                    Value = kvp.Value,
                    SettingGroup = group,
                    UpdatedAtUtc = DateTime.UtcNow,
                    UpdatedByUserId = uid
                });
            }
            else
            {
                setting.Value = kvp.Value;
                setting.SettingGroup = group;
                setting.UpdatedAtUtc = DateTime.UtcNow;
                setting.UpdatedByUserId = uid;
                _context.SystemSettings.Update(setting);
            }
        }
        
        await _context.SaveChangesAsync();
    }
}
