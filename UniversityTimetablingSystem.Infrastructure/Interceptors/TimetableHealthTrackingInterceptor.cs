using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Infrastructure.Interceptors;

public class TimetableHealthTrackingInterceptor : SaveChangesInterceptor
{
    private readonly AsyncLocal<System.Collections.Generic.List<Timetable>?> _attachedStubs = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        UpdateTimetableHealthStaleFlags(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        UpdateTimetableHealthStaleFlags(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        DetachStubs(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        DetachStubs(eventData.Context);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        DetachStubs(eventData.Context);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        DetachStubs(eventData.Context);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void DetachStubs(DbContext? context)
    {
        var stubs = _attachedStubs.Value;
        _attachedStubs.Value = null;
        if (context == null || stubs == null || stubs.Count == 0) return;

        foreach (var stub in stubs)
        {
            var entry = context.Entry(stub);
            if (entry.State != EntityState.Detached)
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    private void UpdateTimetableHealthStaleFlags(DbContext? context)
    {
        if (context == null || HealthScanContext.IsScanning) return;

        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified || e.State == EntityState.Deleted)
            .ToList();

        var timetableIdsToStale = new System.Collections.Generic.HashSet<int>();

        foreach (var entry in entries)
        {
            if (entry.Entity is ScheduleEntry scheduleEntry && scheduleEntry.TimetableId > 0)
            {
                timetableIdsToStale.Add(scheduleEntry.TimetableId);
            }
            else if (entry.Entity is UnscheduledSession unscheduledSession && unscheduledSession.TimetableId > 0)
            {
                timetableIdsToStale.Add(unscheduledSession.TimetableId);
            }
            else if (entry.Entity is Timetable timetable && timetable.Id > 0)
            {
                if (entry.State == EntityState.Modified)
                {
                    var isOnlyHealthChanged = entry.Properties
                        .Where(p => p.IsModified)
                        .All(p => p.Metadata.Name == nameof(Timetable.HealthStatus) || 
                                  p.Metadata.Name == nameof(Timetable.IsHealthStale) || 
                                  p.Metadata.Name == nameof(Timetable.CriticalIssuesCount) ||
                                  p.Metadata.Name == nameof(Timetable.WarningsCount) ||
                                  p.Metadata.Name == nameof(Timetable.UnscheduledCount) ||
                                  p.Metadata.Name == nameof(Timetable.LastHealthScanTime));
                                  
                    if (!isOnlyHealthChanged)
                    {
                        timetableIdsToStale.Add(timetable.Id);
                    }
                }
            }
        }

        if (timetableIdsToStale.Any())
        {
            var stubs = new System.Collections.Generic.List<Timetable>();
            foreach (var id in timetableIdsToStale)
            {
                if (id <= 0) continue;

                var timetableEntry = context.ChangeTracker.Entries<Timetable>().FirstOrDefault(e => e.Entity.Id == id);
                if (timetableEntry != null)
                {
                    if (timetableEntry.State == EntityState.Added || timetableEntry.State == EntityState.Deleted)
                        continue;

                    var isBeingScanned = timetableEntry.Properties.Any(p => p.Metadata.Name == nameof(Timetable.IsHealthStale) && p.IsModified && (bool)p.CurrentValue! == false);
                    
                    if (!isBeingScanned)
                    {
                        timetableEntry.Entity.IsHealthStale = true;
                        timetableEntry.Entity.HealthStatus = "Stale";
                    }
                }
                else
                {
                    var stub = new Timetable { Id = id, IsHealthStale = true, HealthStatus = "Stale" };
                    var attached = context.Attach(stub);
                    attached.Property(t => t.IsHealthStale).IsModified = true;
                    attached.Property(t => t.HealthStatus).IsModified = true;
                    stubs.Add(stub);
                }
            }

            if (stubs.Count > 0)
                _attachedStubs.Value = stubs;
        }
    }
}
