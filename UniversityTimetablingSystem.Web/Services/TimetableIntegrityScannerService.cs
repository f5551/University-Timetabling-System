using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Infrastructure.Interceptors;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Services;

public class TimetableIntegrityScannerService : ITimetableIntegrityScannerService
{
    private readonly AppDbContext _db;
    private readonly IScheduleConflictService _conflictService;
    private readonly ILogger<TimetableIntegrityScannerService> _logger;

    // Resource-Holding statuses
    private static readonly TimetableStatus[] ResourceHoldingStatuses = {
        TimetableStatus.Generated,
        TimetableStatus.SubmittedForApproval,
        TimetableStatus.UnderReview,
        TimetableStatus.NeedsRevision,
        TimetableStatus.Approved,
        TimetableStatus.Published
    };

    // Critical Conflict Types
    private static readonly string[] CriticalConflictTypes = {
        "RoomConflict",
        "InstructorConflict",
        "GroupConflict",
        "SubgroupOverlap",
        "RoomTypeMismatch",
        "RoomCapacityViolation", // Only critical ones
        "MissingRequiredResource",
        "ConsecutiveBlockBroken"
    };

    public TimetableIntegrityScannerService(AppDbContext db, IScheduleConflictService conflictService, ILogger<TimetableIntegrityScannerService> logger)
    {
        _db = db;
        _conflictService = conflictService;
        _logger = logger;
    }

    private IQueryable<Timetable> ApplyFilter(IQueryable<Timetable> query, TimetableIndexFilterVm filter)
    {
        if (filter.SemesterId.HasValue && filter.SemesterId > 0)
            query = query.Where(t => t.SemesterId == filter.SemesterId);
        if (filter.ProgramId.HasValue && filter.ProgramId > 0)
            query = query.Where(t => t.ProgramId == filter.ProgramId);
        if (filter.StudyYear.HasValue && filter.StudyYear > 0)
            query = query.Where(t => t.StudyYear == filter.StudyYear);
        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<TimetableStatus>(filter.Status, out var status))
            query = query.Where(t => t.Status == status);
        
        return query;
    }

    public async Task<TimetableIndexHealthSummaryVm> GetIndexHealthSummaryAsync(TimetableIndexFilterVm filter)
    {
        var sw = Stopwatch.StartNew();
        var query = _db.Timetables.AsNoTracking();
        query = ApplyFilter(query, filter);

        var stats = await query.Select(t => new {
            t.Id,
            t.Status,
            t.HealthStatus,
            t.CriticalIssuesCount,
            t.WarningsCount,
            t.UnscheduledCount,
            t.IsHealthStale,
            t.LastHealthScanTime,
            Completion = t.Entries.Any() ? 100.0 : 0.0 // Simplified for brevity. Proper completion rate depends on your logic.
        }).ToListAsync();

        var summary = new TimetableIndexHealthSummaryVm
        {
            TotalTimetables = stats.Count,
            ResourceHoldingCount = stats.Count(x => ResourceHoldingStatuses.Contains(x.Status)),
            PendingApprovalCount = stats.Count(x => x.Status == TimetableStatus.SubmittedForApproval || x.Status == TimetableStatus.UnderReview),
            PublishedCount = stats.Count(x => x.Status == TimetableStatus.Published),
            NeedsCheckCount = stats.Count(x => x.IsHealthStale || string.IsNullOrEmpty(x.HealthStatus)),
            
            // Derive health based on priority rules
            CleanCount = stats.Count(x => !x.IsHealthStale && x.CriticalIssuesCount == 0 && x.UnscheduledCount == 0 && x.WarningsCount == 0),
            CriticalIssuesCount = stats.Count(x => !x.IsHealthStale && x.CriticalIssuesCount > 0),
            UnscheduledSessionsCount = stats.Count(x => !x.IsHealthStale && x.UnscheduledCount > 0),
            WarningsCount = stats.Count(x => !x.IsHealthStale && x.WarningsCount > 0 && x.CriticalIssuesCount == 0 && x.UnscheduledCount == 0),
            
            AverageCompletion = stats.Any() ? stats.Average(x => x.Completion) : 0,
            LastScanTime = stats.Max(x => x.LastHealthScanTime),
            ScannedTimetablesCount = stats.Count(x => !x.IsHealthStale)
        };

        sw.Stop();
        _logger.LogInformation($"Health summary loaded in {sw.ElapsedMilliseconds}ms.");
        return summary;
    }

    public async Task<List<int>> GetTimetableIdsToScanAsync(TimetableIndexFilterVm filter, bool forceFullRescan = false)
    {
        var query = _db.Timetables.AsNoTracking();
        query = ApplyFilter(query, filter);

        if (!forceFullRescan)
        {
            query = query.Where(t => t.IsHealthStale || t.HealthStatus == null || t.HealthStatus == "" || t.LastHealthScanTime == null);
        }

        var ids = await query.Select(t => t.Id).ToListAsync();
        _logger.LogInformation($"Run scan started. ToScan: {ids.Count}, Force: {forceFullRescan}.");
        return ids;
    }

    public async Task<TimetableIntegrityScanResultVm> ScanVisibleTimetablesAsync(TimetableIndexFilterVm filter)
    {
        // Legacy fallback, chunked scanning happens on UI now
        var ids = await GetTimetableIdsToScanAsync(filter, false);
        var result = new TimetableIntegrityScanResultVm { Success = true };

        foreach (var id in ids)
        {
            var singleResult = await ScanTimetableAsync(id);
            if (singleResult.Success)
            {
                result.CriticalIssues.AddRange(singleResult.CriticalIssues);
                result.Warnings.AddRange(singleResult.Warnings);
                result.UnscheduledSessions.AddRange(singleResult.UnscheduledSessions);
                
                foreach (var kvp in singleResult.TimetableHealthStatuses)
                {
                    result.TimetableHealthStatuses[kvp.Key] = kvp.Value;
                }
            }
        }

        result.Summary = await GetIndexHealthSummaryAsync(filter);
        result.Message = $"Successfully scanned {ids.Count} timetables.";
        return result;
    }

    public async Task<TimetableIntegrityScanResultVm> ScanTimetableAsync(int timetableId)
    {
        var sw = Stopwatch.StartNew();
        HealthScanContext.IsScanning = true;
        try
        {
            var timetable = await _db.Timetables
                .Include(t => t.Program)
                .Include(t => t.Semester)
                .FirstOrDefaultAsync(t => t.Id == timetableId);
                
            if (timetable == null) return new TimetableIntegrityScanResultVm { Success = false, Message = "Not found" };

            // 1. Trigger Recalculate
            var recalcSw = Stopwatch.StartNew();
            var conflictSummary = await _conflictService.RecalculateTimetableConflictsAsync(timetableId);
            recalcSw.Stop();
            
            // 2. Fetch fresh conflicts and classify
            var countsSw = Stopwatch.StartNew();
            var conflicts = await _db.ScheduleConflicts
                .AsNoTracking()
                .Include(c => c.AffectedCourse)
                .Include(c => c.AffectedInstructor)
                .Include(c => c.AffectedRoom)
                .Include(c => c.AffectedGroup)
                .Where(c => c.TimetableId == timetableId && c.Status != "Ignored" && c.Status != "Resolved")
                .ToListAsync();
                
            var unscheduled = await _db.UnscheduledSessions
                .AsNoTracking()
                .Where(u => u.TimetableId == timetableId)
                .ToListAsync();
            countsSw.Stop();

            var criticalList = new List<TimetableIntegrityIssueVm>();
            var warningList = new List<TimetableIntegrityIssueVm>();
            var unscheduledList = new List<TimetableIntegrityIssueVm>();

            // Process Conflicts
            foreach (var c in conflicts)
            {
                var vm = new TimetableIntegrityIssueVm
                {
                    TimetableId = timetable.Id,
                    TimetableName = timetable.Name,
                    TimetableStatus = timetable.Status.ToString(),
                    ProgramCode = timetable.Program?.Code ?? "",
                    SemesterName = timetable.Semester?.NameEn ?? "",
                    StudyYear = timetable.StudyYear?.ToString() ?? "",
                    IssueType = "Conflict",
                    Severity = CriticalConflictTypes.Contains(c.ConflictType) || c.Severity == "Critical" ? "Critical" : "Warning",
                    CourseCode = c.AffectedCourse?.Code,
                    InstructorName = c.AffectedInstructor?.NameEn,
                    RoomCode = c.AffectedRoom?.Code,
                    GroupName = c.AffectedGroup?.Code,
                    Day = c.DayOfWeek,
                    TimeSlot = c.AffectedTimeSlotId.HasValue ? $"Slot {c.AffectedTimeSlotId}" : null, // Simplified
                    ShortReason = c.Title,
                    SuggestedFix = c.SuggestedAction
                };

                // Avoid dense scheduling as warning based on user constraints
                if (c.ConflictType.Contains("Dense") || c.ConflictType.Contains("HighPressure") || c.Title.Contains("High pressure") || c.Title.Contains("High utilization"))
                {
                    continue; // Ignore completely for Health Scan
                }

                if (vm.Severity == "Critical")
                    criticalList.Add(vm);
                else
                    warningList.Add(vm);
            }

            // Add Approval/Publish guards
            if (ResourceHoldingStatuses.Contains(timetable.Status) && (criticalList.Any() || unscheduled.Any()))
            {
                criticalList.Add(new TimetableIntegrityIssueVm
                {
                    TimetableId = timetable.Id,
                    TimetableName = timetable.Name,
                    TimetableStatus = timetable.Status.ToString(),
                    ProgramCode = timetable.Program?.Code ?? "",
                    SemesterName = timetable.Semester?.NameEn ?? "",
                    StudyYear = timetable.StudyYear?.ToString() ?? "",
                    IssueType = "GuardViolation",
                    Severity = "Critical",
                    ShortReason = $"Timetable is {timetable.Status} but contains critical conflicts or unscheduled sessions."
                });
            }

            foreach (var u in unscheduled)
            {
                unscheduledList.Add(new TimetableIntegrityIssueVm
                {
                    TimetableId = timetable.Id,
                    TimetableName = timetable.Name,
                    TimetableStatus = timetable.Status.ToString(),
                    ProgramCode = timetable.Program?.Code ?? "",
                    SemesterName = timetable.Semester?.NameEn ?? "",
                    StudyYear = timetable.StudyYear?.ToString() ?? "",
                    IssueType = "Unscheduled",
                    Severity = "Critical",
                    CourseCode = u.CourseCode ?? "Unknown",
                    GroupName = u.StudentGroupCode ?? u.StudentGroupName,
                    InstructorName = u.InstructorName,
                    ShortReason = !string.IsNullOrEmpty(u.FailureReasonTitle) ? u.FailureReasonTitle : "Not scheduled."
                });
            }

            var healthUpdateSw = Stopwatch.StartNew();
            // Update Timetable Entity
            timetable.CriticalIssuesCount = criticalList.Count;
            timetable.WarningsCount = warningList.Count;
            timetable.UnscheduledCount = unscheduledList.Count;
            timetable.LastHealthScanTime = DateTime.UtcNow;
            timetable.IsHealthStale = false;

            // HealthStatus priority
            if (timetable.CriticalIssuesCount > 0) timetable.HealthStatus = "Critical";
            else if (timetable.UnscheduledCount > 0) timetable.HealthStatus = "Unscheduled";
            else if (timetable.WarningsCount > 0) timetable.HealthStatus = "Warning";
            else timetable.HealthStatus = "Clean";

            await _db.SaveChangesAsync(); // No need for _db.Update(timetable) as it tracks it
            healthUpdateSw.Stop();
            
            sw.Stop();
            _logger.LogInformation($"Timetable {timetableId} recalculated in {sw.ElapsedMilliseconds}ms (Recalculate: {recalcSw.ElapsedMilliseconds}ms, Counts: {countsSw.ElapsedMilliseconds}ms, Health Update: {healthUpdateSw.ElapsedMilliseconds}ms).");

            var result = new TimetableIntegrityScanResultVm { Success = true };
            result.CriticalIssues = criticalList;
            result.Warnings = warningList;
            result.UnscheduledSessions = unscheduledList;
            result.TimetableHealthStatuses[timetable.Id] = timetable.HealthStatus;

            return result;
        }
        finally
        {
            HealthScanContext.IsScanning = false;
        }
    }

    public async Task<TimetableIntegrityScanResultVm> GetTimetableHealthDetailsAsync(int timetableId)
    {
        var sw = Stopwatch.StartNew();
        var timetable = await _db.Timetables
            .AsNoTracking()
            .Include(t => t.Program)
            .Include(t => t.Semester)
            .FirstOrDefaultAsync(t => t.Id == timetableId);
            
        if (timetable == null) return new TimetableIntegrityScanResultVm { Success = false, Message = "Not found" };

        var conflicts = await _db.ScheduleConflicts
            .AsNoTracking()
            .Include(c => c.AffectedCourse)
            .Include(c => c.AffectedInstructor)
            .Include(c => c.AffectedRoom)
            .Include(c => c.AffectedGroup)
            .Where(c => c.TimetableId == timetableId && c.Status != "Ignored" && c.Status != "Resolved")
            .ToListAsync();
            
        var unscheduled = await _db.UnscheduledSessions
            .AsNoTracking()
            .Where(u => u.TimetableId == timetableId)
            .ToListAsync();

        var criticalList = new List<TimetableIntegrityIssueVm>();
        var warningList = new List<TimetableIntegrityIssueVm>();
        var unscheduledList = new List<TimetableIntegrityIssueVm>();

        // Process Conflicts
        foreach (var c in conflicts)
        {
            var vm = new TimetableIntegrityIssueVm
            {
                TimetableId = timetable.Id,
                TimetableName = timetable.Name,
                TimetableStatus = timetable.Status.ToString(),
                ProgramCode = timetable.Program?.Code ?? "",
                SemesterName = timetable.Semester?.NameEn ?? "",
                StudyYear = timetable.StudyYear?.ToString() ?? "",
                IssueType = "Conflict",
                Severity = CriticalConflictTypes.Contains(c.ConflictType) || c.Severity == "Critical" ? "Critical" : "Warning",
                CourseCode = c.AffectedCourse?.Code,
                InstructorName = c.AffectedInstructor?.NameEn,
                RoomCode = c.AffectedRoom?.Code,
                GroupName = c.AffectedGroup?.Code,
                Day = c.DayOfWeek,
                TimeSlot = c.AffectedTimeSlotId.HasValue ? $"Slot {c.AffectedTimeSlotId}" : null, // Simplified
                ShortReason = c.Title,
                SuggestedFix = c.SuggestedAction
            };

            if (c.ConflictType.Contains("Dense") || c.ConflictType.Contains("HighPressure") || c.Title.Contains("High pressure") || c.Title.Contains("High utilization"))
            {
                continue;
            }

            if (vm.Severity == "Critical")
                criticalList.Add(vm);
            else
                warningList.Add(vm);
        }

        if (ResourceHoldingStatuses.Contains(timetable.Status) && (criticalList.Any() || unscheduled.Any()))
        {
            criticalList.Add(new TimetableIntegrityIssueVm
            {
                TimetableId = timetable.Id,
                TimetableName = timetable.Name,
                TimetableStatus = timetable.Status.ToString(),
                ProgramCode = timetable.Program?.Code ?? "",
                SemesterName = timetable.Semester?.NameEn ?? "",
                StudyYear = timetable.StudyYear?.ToString() ?? "",
                IssueType = "GuardViolation",
                Severity = "Critical",
                ShortReason = $"Timetable is {timetable.Status} but contains critical conflicts or unscheduled sessions."
            });
        }

        foreach (var u in unscheduled)
        {
            unscheduledList.Add(new TimetableIntegrityIssueVm
            {
                TimetableId = timetable.Id,
                TimetableName = timetable.Name,
                TimetableStatus = timetable.Status.ToString(),
                ProgramCode = timetable.Program?.Code ?? "",
                SemesterName = timetable.Semester?.NameEn ?? "",
                StudyYear = timetable.StudyYear?.ToString() ?? "",
                IssueType = "Unscheduled",
                Severity = "Critical",
                CourseCode = u.CourseCode ?? "Unknown",
                GroupName = u.StudentGroupCode ?? u.StudentGroupName,
                InstructorName = u.InstructorName,
                ShortReason = !string.IsNullOrEmpty(u.FailureReasonTitle) ? u.FailureReasonTitle : "Not scheduled."
            });
        }

        sw.Stop();
        _logger.LogInformation($"Timetable {timetableId} health details loaded in {sw.ElapsedMilliseconds}ms (Read-only Modal).");

        var result = new TimetableIntegrityScanResultVm { Success = true };
        result.CriticalIssues = criticalList;
        result.Warnings = warningList;
        result.UnscheduledSessions = unscheduledList;
        result.TimetableHealthStatuses[timetable.Id] = timetable.HealthStatus ?? "Stale";
        
        return result;
    }

    public async Task MarkTimetableHealthStaleAsync(int timetableId, string reason)
    {
        HealthScanContext.IsScanning = true;
        try
        {
            var count = await _db.Timetables
                .Where(t => t.Id == timetableId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.IsHealthStale, true)
                    .SetProperty(t => t.HealthStatus, "Stale"));
        }
        finally
        {
            HealthScanContext.IsScanning = false;
        }
    }

    public async Task RecalculateAfterTimetableMutationAsync(int timetableId, string operation)
    {
        var autoScanOperations = new[] { "Generate", "Regenerate", "Publish", "BulkPublish", "SubmitForApproval", "Approve" };
        
        if (autoScanOperations.Contains(operation))
        {
            await ScanTimetableAsync(timetableId);
        }
        else
        {
            await MarkTimetableHealthStaleAsync(timetableId, $"Mutation: {operation}");
        }
    }
}
