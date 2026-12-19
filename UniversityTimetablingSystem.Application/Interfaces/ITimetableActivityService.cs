using System.Collections.Generic;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Application.Interfaces;

public interface ITimetableActivityService
{
    Task LogAsync(int timetableId, string action, string title, string description, string? oldValues = null, string? newValues = null);
    Task<List<ActivityLog>> GetForTimetableAsync(int timetableId);
}
