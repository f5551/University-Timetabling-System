using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class TimetableDeletionService : ITimetableDeletionService
{
    private readonly AppDbContext _db;
    private readonly ILogger<TimetableDeletionService> _logger;

    public TimetableDeletionService(AppDbContext db, ILogger<TimetableDeletionService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<TimetableDeletionSummary> GetDeletionSummaryAsync(int timetableId)
    {
        return new TimetableDeletionSummary
        {
            ScheduleEntriesCount = await _db.ScheduleEntries.CountAsync(e => e.TimetableId == timetableId),
            UnscheduledSessionsCount = await _db.UnscheduledSessions.CountAsync(u => u.TimetableId == timetableId),
            ApprovalRecordsCount = await _db.TimetableApprovalRequests.CountAsync(r => r.TimetableId == timetableId) + 
                                   await _db.TimetableApprovalDecisions.CountAsync(d => d.TimetableId == timetableId),
            NotificationsCount = await _db.Notifications.CountAsync(n => 
                (n.EntityType == "Timetable" && n.EntityId == timetableId) || 
                n.LinkUrl == $"/Timetables/Details/{timetableId}"),
            ConflictsCount = await _db.ScheduleConflicts.CountAsync(c => c.TimetableId == timetableId || 
                                                                       c.FirstScheduleEntry!.TimetableId == timetableId || 
                                                                       (c.SecondScheduleEntry != null && c.SecondScheduleEntry.TimetableId == timetableId)),
            LabSubgroupsCount = await _db.TimetableLabSubgroups.CountAsync(l => l.TimetableId == timetableId),
            GenerationRunsCount = await _db.GenerationRuns.CountAsync(g => g.TimetableId == timetableId),
            ActivityLogsCount = await _db.ActivityLogs.CountAsync(a => (a.EntityName == "Timetable" || a.Category == "Timetables") && a.EntityId == timetableId)
        };
    }

    public async Task<bool> DeleteTimetablePermanentlyAsync(int timetableId, string currentUserId)
    {
        var timetable = await _db.Timetables.FindAsync(timetableId);
        if (timetable == null) return false;

        var counts = await GetDeletionSummaryAsync(timetableId);

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // 1. Conflicts
            var conflicts = await _db.ScheduleConflicts
                .Where(c => c.TimetableId == timetableId || 
                            c.FirstScheduleEntry!.TimetableId == timetableId || 
                            (c.SecondScheduleEntry != null && c.SecondScheduleEntry.TimetableId == timetableId))
                .ToListAsync();
            _db.ScheduleConflicts.RemoveRange(conflicts);

            // 2. Notifications
            var notifications = await _db.Notifications
                .Where(n => 
                    (n.EntityType == "Timetable" && n.EntityId == timetableId) || 
                    n.LinkUrl == $"/Timetables/Details/{timetableId}")
                .ToListAsync();
            _db.Notifications.RemoveRange(notifications);

            // 3. ActivityLogs (Optional, but deleting to maintain clean state)
            var logs = await _db.ActivityLogs
                .Where(a => (a.EntityName == "Timetable" || a.Category == "Timetables") && a.EntityId == timetableId)
                .ToListAsync();
            _db.ActivityLogs.RemoveRange(logs);

            // 4. Approvals
            var decisions = await _db.TimetableApprovalDecisions.Where(d => d.TimetableId == timetableId).ToListAsync();
            _db.TimetableApprovalDecisions.RemoveRange(decisions);

            var requests = await _db.TimetableApprovalRequests.Where(r => r.TimetableId == timetableId).ToListAsync();
            _db.TimetableApprovalRequests.RemoveRange(requests);

            // 5. GenerationRuns
            var genRuns = await _db.GenerationRuns.Where(g => g.TimetableId == timetableId).ToListAsync();
            _db.GenerationRuns.RemoveRange(genRuns);

            // 6. UnscheduledSessions
            var unscheduled = await _db.UnscheduledSessions.Where(u => u.TimetableId == timetableId).ToListAsync();
            _db.UnscheduledSessions.RemoveRange(unscheduled);

            // 7. ScheduleEntries
            var entries = await _db.ScheduleEntries.Where(e => e.TimetableId == timetableId).ToListAsync();
            _db.ScheduleEntries.RemoveRange(entries);

            // 8. TimetableLabSubgroups
            var labSubgroups = await _db.TimetableLabSubgroups.Where(l => l.TimetableId == timetableId).ToListAsync();
            _db.TimetableLabSubgroups.RemoveRange(labSubgroups);

            // 9. The Timetable itself
            _db.Timetables.Remove(timetable);

            await _db.SaveChangesAsync();

            // Sanity Check
            bool orphansExist = await _db.ScheduleEntries.AnyAsync(e => e.TimetableId == timetableId) ||
                                await _db.UnscheduledSessions.AnyAsync(u => u.TimetableId == timetableId) ||
                                await _db.TimetableLabSubgroups.AnyAsync(l => l.TimetableId == timetableId) ||
                                await _db.TimetableApprovalRequests.AnyAsync(r => r.TimetableId == timetableId) ||
                                await _db.ScheduleConflicts.AnyAsync(c => c.TimetableId == timetableId);

            if (orphansExist)
            {
                await transaction.RollbackAsync();
                _logger.LogError($"[Hard Delete Failed] Sanity check failed for Timetable {timetableId}. Orphans detected.");
                return false;
            }

            await transaction.CommitAsync();

            // Log the hard deletion event
            _logger.LogInformation($"[Hard Delete Success] Timetable '{timetable.Name}' (ID: {timetableId}) deleted permanently by UserId: {currentUserId}. " +
                                   $"Deleted: {counts.ScheduleEntriesCount} Entries, {counts.ConflictsCount} Conflicts, {counts.ApprovalRecordsCount} Approvals, {counts.NotificationsCount} Notifications.");

            return true;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, $"[Hard Delete Error] Failed to delete Timetable {timetableId}.");
            return false;
        }
    }
}
