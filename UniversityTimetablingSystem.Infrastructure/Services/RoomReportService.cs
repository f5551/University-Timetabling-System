using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class RoomReportService : IRoomReportService
{
    private readonly AppDbContext _db;
    public RoomReportService(AppDbContext db) { _db = db; }

    public async Task<RoomReportSummary> GetReportAsync(int? semesterId = null, string? utilizationScope = null, int? selectedTimetableId = null)
    {
        // Default to current semester if not provided and not -1 (All Semesters)
        if (!semesterId.HasValue)
        {
            var currentSem = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
            if (currentSem != null)
                semesterId = currentSem.Id;
        }

        var rooms = await _db.Rooms.Include(r => r.BuildingRef).AsNoTracking().OrderBy(r => r.Type).ThenBy(r => r.Code).ToListAsync();
        var slotsCount = Math.Max(1, await _db.TimeSlots.CountAsync(t => t.IsActive));
        var entriesQuery = _db.ScheduleEntries.AsNoTracking().Include(e => e.Timetable).AsQueryable();
        
        if (semesterId.HasValue && semesterId.Value != -1)
        {
            entriesQuery = entriesQuery.Where(e => e.Timetable != null && e.Timetable.SemesterId == semesterId.Value);
        }

        int allowedDaysCount = 6; // Default to 6
        int allowedSlotsCount = slotsCount;
        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;

        if (!string.IsNullOrEmpty(utilizationScope))
        {
            if (utilizationScope == "PublishedOnly")
                entriesQuery = entriesQuery.Where(e => e.Timetable != null && e.Timetable.Status == Domain.Enums.TimetableStatus.Published);
            else if (utilizationScope == "ApprovedAndPublished" || utilizationScope == "ResourceHolding")
                entriesQuery = entriesQuery.Where(e => e.Timetable != null && resourceHoldingStatuses.Contains(e.Timetable.Status));
            else if (utilizationScope == "GeneratedOnly")
                entriesQuery = entriesQuery.Where(e => e.Timetable != null && (e.Timetable.Status == Domain.Enums.TimetableStatus.Generated || e.Timetable.Status == Domain.Enums.TimetableStatus.Draft));
            else if (utilizationScope == "SelectedTimetable" && selectedTimetableId.HasValue)
            {
                entriesQuery = entriesQuery.Where(e => e.TimetableId == selectedTimetableId.Value);
                var tt = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == selectedTimetableId.Value);
                if (tt != null)
                {
                    var ttDays = tt.GetAllowedDaysList();
                    if (ttDays.Count > 0) allowedDaysCount = ttDays.Count;
                    if (!string.IsNullOrWhiteSpace(tt.AllowedTimeSlotIds))
                    {
                        var slots = tt.AllowedTimeSlotIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => int.TryParse(s, out var i) ? i : 0).Where(i => i > 0).ToList();
                        if (slots.Count > 0) allowedSlotsCount = slots.Count;
                    }
                }
            }
        }

        var entries = await entriesQuery.ToListAsync();
        var availableSlotsForScope = allowedDaysCount * allowedSlotsCount;

        var reports = rooms.Select(r =>
        {
            var roomEntries = entries.Where(e => e.RoomId == r.Id).ToList();
            var rawBookings = roomEntries.Count;
            var usedDistinctSlots = roomEntries.Select(e => new { e.Day, e.TimeSlotId }).Distinct().Count();
            var duplicateOverlaps = rawBookings - usedDistinctSlots;
            var hasOverlap = duplicateOverlaps > 0;
            
            var util = availableSlotsForScope > 0 ? Math.Round(usedDistinctSlots * 100.0 / availableSlotsForScope, 1) : 0;
            
            var overlappingGroups = roomEntries.GroupBy(e => new { e.Day, e.TimeSlotId }).Where(g => g.Count() > 1).ToList();
            var hasOfficialOverlap = hasOverlap && overlappingGroups.Any(g => 
                g.Count(e => e.Timetable != null && resourceHoldingStatuses.Contains(e.Timetable.Status)) > 1
            );

            var isSelectedTimetable = utilizationScope == "SelectedTimetable";

            var issues = new List<string>();
            if (!r.IsActive) issues.Add("Room is inactive");
            if (r.Capacity <= 0) issues.Add("Missing capacity");
            if (string.IsNullOrWhiteSpace(r.Building) && r.BuildingId == null) issues.Add("Missing building");
            
            if ((isSelectedTimetable && hasOverlap) || hasOfficialOverlap)
                issues.Add("Has conflicts");
            else if (hasOverlap)
                issues.Add("Draft/Generated Overlap");

            string status =
                (issues.Count > 0 && r.Capacity <= 0) ? "MissingData" :
                ((isSelectedTimetable && hasOverlap) || hasOfficialOverlap) ? "Has Conflicts" :
                hasOverlap ? "Draft/Generated Overlap" :
                (utilizationScope == "All" && rawBookings > availableSlotsForScope) ? "High Load" :
                util > 90 ? "High Load" :
                util == 0 ? "Unused" :
                util < 25 ? "LowOccupancy" :
                "Ready";

            return new RoomReport
            {
                Id = r.Id,
                Code = r.Code,
                Name = r.Name,
                Building = r.BuildingRef?.NameEn ?? r.Building ?? "",
                Floor = r.Floor,
                Capacity = r.Capacity,
                Type = UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.GetNormalizedName(r.Type),
                Status = status,
                UtilizationPct = util,
                ScheduledSessions = rawBookings,
                HasProjector = r.HasProjector,
                HasComputers = r.HasComputers,
                HasWhiteboard = r.HasWhiteboard,
                IsActive = r.IsActive,
                Notes = r.Notes,
                Issues = issues
            };
        }).ToList();

        return new RoomReportSummary
        {
            TotalRooms = reports.Count,
            ReadyRooms = reports.Count(r => r.Status == "Ready"),
            InactiveRooms = reports.Count(r => !r.IsActive),
            MissingDataRooms = reports.Count(r => r.Status == "MissingData"),
            HasConflictsRooms = reports.Count(r => r.Status == "Has Conflicts"),
            DraftGeneratedOverlapRooms = reports.Count(r => r.Status == "Draft/Generated Overlap"),
            UtilizationRate = reports.Count > 0 ? Math.Round(reports.Average(r => r.UtilizationPct), 1) : 0,
            Rooms = reports
        };
    }

    public async Task<List<Application.DTOs.Rooms.RoomConflictDetailDto>> GetRoomConflictsAsync(int roomId, int? semesterId = null, string? utilizationScope = null, int? selectedTimetableId = null)
    {
        var conflicts = new List<Application.DTOs.Rooms.RoomConflictDetailDto>();

        if (!semesterId.HasValue)
        {
            var currentSem = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.IsCurrent);
            if (currentSem != null) semesterId = currentSem.Id;
        }

        var entriesQuery = _db.ScheduleEntries
            .AsNoTracking()
            .Include(e => e.Timetable)
            .Include(e => e.Course)
            .Include(e => e.Instructor)
            .Include(e => e.Group)
            .Include(e => e.TimeSlot)
            .Where(e => e.RoomId == roomId)
            .AsQueryable();

        if (semesterId.HasValue && semesterId.Value != -1)
        {
            entriesQuery = entriesQuery.Where(e => e.Timetable != null && e.Timetable.SemesterId == semesterId.Value);
        }

        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;

        if (!string.IsNullOrEmpty(utilizationScope))
        {
            if (utilizationScope == "PublishedOnly")
                entriesQuery = entriesQuery.Where(e => e.Timetable != null && e.Timetable.Status == Domain.Enums.TimetableStatus.Published);
            else if (utilizationScope == "ApprovedAndPublished" || utilizationScope == "ResourceHolding")
                entriesQuery = entriesQuery.Where(e => e.Timetable != null && resourceHoldingStatuses.Contains(e.Timetable.Status));
            else if (utilizationScope == "GeneratedOnly")
                entriesQuery = entriesQuery.Where(e => e.Timetable != null && (e.Timetable.Status == Domain.Enums.TimetableStatus.Generated || e.Timetable.Status == Domain.Enums.TimetableStatus.Draft));
            else if (utilizationScope == "SelectedTimetable" && selectedTimetableId.HasValue)
                entriesQuery = entriesQuery.Where(e => e.TimetableId == selectedTimetableId.Value);
        }

        var entries = await entriesQuery.ToListAsync();

        var grouped = entries.GroupBy(e => new { e.Day, e.TimeSlotId }).Where(g => g.Count() > 1).ToList();

        foreach (var group in grouped)
        {
            var list = group.ToList();
            // Compare each pair in the group
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++)
                {
                    var e1 = list[i];
                    var e2 = list[j];
                    
                    var tt1Official = e1.Timetable != null && resourceHoldingStatuses.Contains(e1.Timetable.Status);
                    var tt2Official = e2.Timetable != null && resourceHoldingStatuses.Contains(e2.Timetable.Status);
                    
                    string conflictType = "Draft/Generated Overlap";
                    if (tt1Official && tt2Official)
                        conflictType = "Real Conflict";
                    
                    conflicts.Add(new Application.DTOs.Rooms.RoomConflictDetailDto
                    {
                        Day = (int)e1.Day,
                        DayName = e1.Day.ToString(),
                        TimeSlotId = e1.TimeSlotId,
                        TimeSlotName = e1.TimeSlot?.Name ?? $"Slot {e1.TimeSlotId}",
                        
                        Timetable1Id = e1.TimetableId,
                        Timetable1Name = e1.Timetable?.Name ?? "Unknown",
                        Course1 = e1.Course?.Code ?? "Unknown",
                        Instructor1 = e1.Instructor?.NameEn ?? "Unknown",
                        Group1 = e1.Group?.Name ?? "Unknown",
                        Timetable1Status = e1.Timetable?.Status.ToString() ?? "Unknown",
                        
                        Timetable2Id = e2.TimetableId,
                        Timetable2Name = e2.Timetable?.Name ?? "Unknown",
                        Course2 = e2.Course?.Code ?? "Unknown",
                        Instructor2 = e2.Instructor?.NameEn ?? "Unknown",
                        Group2 = e2.Group?.Name ?? "Unknown",
                        Timetable2Status = e2.Timetable?.Status.ToString() ?? "Unknown",
                        
                        ConflictType = conflictType
                    });
                }
            }
        }

        return conflicts.OrderBy(c => c.Day).ThenBy(c => c.TimeSlotId).ToList();
    }
}
