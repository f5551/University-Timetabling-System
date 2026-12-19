using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class StudentGroupEffectiveCountService : IStudentGroupEffectiveCountService
{
    private readonly AppDbContext _db;

    public StudentGroupEffectiveCountService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<int> GetEffectiveStudentCountAsync(int groupId, int? timetableId)
    {
        if (timetableId.HasValue)
        {
            var snapshot = await _db.TimetableGroupSnapshots
                .FirstOrDefaultAsync(s => s.TimetableId == timetableId.Value && s.StudentGroupId == groupId);
            
            if (snapshot != null)
            {
                return snapshot.StudentCountAtGeneration;
            }
        }

        var group = await _db.Groups.FindAsync(groupId);
        return group?.StudentsCount ?? 0;
    }

    public async Task<TimetableGroupSnapshot?> GetEffectiveGroupInfoAsync(int groupId, int timetableId)
    {
        return await _db.TimetableGroupSnapshots
            .FirstOrDefaultAsync(s => s.TimetableId == timetableId && s.StudentGroupId == groupId);
    }

    public async Task<TimetableGroupSnapshot> CreateSnapshotForGenerationAsync(int groupId, int timetableId)
    {
        var snapshot = await _db.TimetableGroupSnapshots
            .FirstOrDefaultAsync(s => s.TimetableId == timetableId && s.StudentGroupId == groupId);

        if (snapshot != null)
        {
            return snapshot;
        }

        var group = await _db.Groups.FindAsync(groupId);
        if (group == null) throw new System.Exception($"Group {groupId} not found.");

        snapshot = new TimetableGroupSnapshot
        {
            TimetableId = timetableId,
            StudentGroupId = groupId,
            ProgramId = group.ProgramId,
            SemesterId = group.SemesterId,
            StudyYear = group.Year,
            Section = group.Section,
            GroupCode = group.Code,
            GroupName = group.Name,
            StudentCountAtGeneration = group.StudentsCount,
            CreatedAt = System.DateTime.UtcNow
        };

        _db.TimetableGroupSnapshots.Add(snapshot);
        await _db.SaveChangesAsync();

        return snapshot;
    }
}

