using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Services;

public class ScheduleConflictService : IScheduleConflictService
{
    private readonly AppDbContext _db;

    public ScheduleConflictService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ScheduleConflictSummaryVm> RecalculateTimetableConflictsAsync(int timetableId)
    {
        var timetable = await _db.Timetables
            .Include(t => t.Program)
            .Include(t => t.Semester)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == timetableId);

        if (timetable == null) return new ScheduleConflictSummaryVm();

        var allowedDays = timetable.GetAllowedDaysList();

        var entries = await _db.ScheduleEntries
            .Include(e => e.Course)
            .Include(e => e.Instructor)
            .Include(e => e.Room)
            .Include(e => e.Group)
            .Include(e => e.TimeSlot)
            .Include(e => e.TimetableLabSubgroup)
            .AsNoTracking()
            .Where(e => e.TimetableId == timetableId)
            .ToListAsync();

        var newConflicts = new List<ScheduleConflict>();

        // 1. Instructor Conflicts (Critical)
        var instGroups = entries.Where(e => e.InstructorId.HasValue).GroupBy(e => new { e.InstructorId, e.Day, e.TimeSlotId });
        foreach (var g in instGroups.Where(g => g.Count() > 1))
        {
            var first = g.First();
            var second = g.Skip(1).First();
            newConflicts.Add(new ScheduleConflict
            {
                TimetableId = timetableId,
                ConflictType = "InstructorDoubleBooking",
                Severity = "Critical",
                Title = "Instructor double booking",
                Description = $"{first.Instructor?.NameEn} is scheduled for multiple sessions on {first.Day} during {first.TimeSlot?.Name}.",
                SuggestedAction = "Move one of the sessions to another available time slot or assign a different instructor.",
                AffectedInstructorId = first.InstructorId,
                AffectedTimeSlotId = first.TimeSlotId,
                DayOfWeek = first.Day.ToString(),
                FirstScheduleEntryId = first.Id,
                SecondScheduleEntryId = second.Id
            });
        }

        // 2. Room Conflicts (Critical)
        var roomGroups = entries.Where(e => e.RoomId > 0).GroupBy(e => new { e.RoomId, e.Day, e.TimeSlotId });
        foreach (var g in roomGroups.Where(g => g.Count() > 1))
        {
            var first = g.First();
            var second = g.Skip(1).First();
            newConflicts.Add(new ScheduleConflict
            {
                TimetableId = timetableId,
                ConflictType = "RoomDoubleBooking",
                Severity = "Critical",
                Title = "Room double booking",
                Description = $"Room {first.Room?.Name} is used for multiple sessions on {first.Day} during {first.TimeSlot?.Name}.",
                SuggestedAction = "Move one session to another room or time slot.",
                AffectedRoomId = first.RoomId,
                AffectedTimeSlotId = first.TimeSlotId,
                DayOfWeek = first.Day.ToString(),
                FirstScheduleEntryId = first.Id,
                SecondScheduleEntryId = second.Id
            });
        }

        // 2.5 Cross-Timetable Global Conflicts (Critical)
        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
        var globallyReservedEntries = await _db.ScheduleEntries
            .Include(e => e.Timetable)
            .Include(e => e.Room)
            .Include(e => e.Instructor)
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .AsNoTracking()
            .Where(e => e.Timetable != null && 
                        e.Timetable.SemesterId == timetable.SemesterId && 
                        e.TimetableId != timetable.Id && 
                        resourceHoldingStatuses.Contains(e.Timetable.Status))
            .ToListAsync();

        // 2.5.1 Room Global Conflicts
        var thisTimetableEntriesWithRooms = entries.Where(e => e.RoomId > 0).ToList();
        foreach (var entry in thisTimetableEntriesWithRooms)
        {
            var globalOverlap = globallyReservedEntries.FirstOrDefault(ge => ge.RoomId == entry.RoomId && ge.Day == entry.Day && ge.TimeSlotId == entry.TimeSlotId);
            if (globalOverlap != null)
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "CrossTimetableRoomDoubleBooking",
                    Severity = "Critical",
                    Title = "Cross-Timetable Room Conflict",
                    Description = $"Room {entry.Room?.Name} is already used on {entry.Day} during {entry.TimeSlot?.Name} by another timetable ({globalOverlap.Timetable?.Name}).",
                    SuggestedAction = "Archive the older timetable or change the room for this session.",
                    AffectedRoomId = entry.RoomId,
                    AffectedTimeSlotId = entry.TimeSlotId,
                    DayOfWeek = entry.Day.ToString(),
                    FirstScheduleEntryId = entry.Id,
                    SecondScheduleEntryId = globalOverlap.Id
                });
            }
        }

        // 2.5.2 Instructor Global Conflicts
        var thisTimetableEntriesWithInstructors = entries.Where(e => e.InstructorId.HasValue).ToList();
        foreach (var entry in thisTimetableEntriesWithInstructors)
        {
            var globalOverlap = globallyReservedEntries.FirstOrDefault(ge => ge.InstructorId == entry.InstructorId && ge.Day == entry.Day && ge.TimeSlotId == entry.TimeSlotId);
            if (globalOverlap != null)
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "CrossTimetableInstructorDoubleBooking",
                    Severity = "Critical",
                    Title = "Cross-Timetable Instructor Conflict",
                    Description = $"Instructor {entry.Instructor?.NameEn} is already teaching on {entry.Day} during {entry.TimeSlot?.Name} in another timetable ({globalOverlap.Timetable?.Name}).",
                    SuggestedAction = "Assign a different instructor or change the time slot.",
                    AffectedInstructorId = entry.InstructorId,
                    AffectedTimeSlotId = entry.TimeSlotId,
                    DayOfWeek = entry.Day.ToString(),
                    FirstScheduleEntryId = entry.Id,
                    SecondScheduleEntryId = globalOverlap.Id
                });
            }
        }

        // 2.5.3 Student Group Global Conflicts
        var thisTimetableEntriesWithGroups = entries.Where(e => e.GroupId > 0).ToList();
        foreach (var entry in thisTimetableEntriesWithGroups)
        {
            var globalOverlap = globallyReservedEntries.FirstOrDefault(ge => 
                ge.GroupId == entry.GroupId && 
                ge.Day == entry.Day && 
                ge.TimeSlotId == entry.TimeSlotId &&
                (entry.TimetableLabSubgroupId == null || ge.TimetableLabSubgroupId == null || entry.TimetableLabSubgroupId == ge.TimetableLabSubgroupId)
            );

            if (globalOverlap != null)
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "CrossTimetableStudentGroupDoubleBooking",
                    Severity = "Critical",
                    Title = "Cross-Timetable Student Group Conflict",
                    Description = $"Group {entry.Group?.Name} is already scheduled on {entry.Day} during {entry.TimeSlot?.Name} in another timetable ({globalOverlap.Timetable?.Name}).",
                    SuggestedAction = "Move one of the sessions to a different time slot.",
                    AffectedGroupId = entry.GroupId,
                    AffectedTimeSlotId = entry.TimeSlotId,
                    DayOfWeek = entry.Day.ToString(),
                    FirstScheduleEntryId = entry.Id,
                    SecondScheduleEntryId = globalOverlap.Id
                });
            }
        }

        // 3. Student Group Conflicts (Critical)
        var groupGroups = entries.Where(e => e.GroupId > 0).GroupBy(e => new { e.GroupId, e.Day, e.TimeSlotId });
        foreach (var g in groupGroups.Where(g => g.Count() > 1))
        {
            var slotEntries = g.ToList();
            ScheduleEntry? first = null;
            ScheduleEntry? second = null;

            for (int i = 0; i < slotEntries.Count; i++)
            {
                for (int j = i + 1; j < slotEntries.Count; j++)
                {
                    var e1 = slotEntries[i];
                    var e2 = slotEntries[j];
                    
                    if (e1.TimetableLabSubgroupId == null || e2.TimetableLabSubgroupId == null || e1.TimetableLabSubgroupId == e2.TimetableLabSubgroupId)
                    {
                        first = e1;
                        second = e2;
                        break;
                    }
                }
                if (first != null) break;
            }

            if (first != null && second != null)
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "StudentGroupDoubleBooking",
                    Severity = "Critical",
                    Title = "Student group double booking",
                    Description = $"Group {first.Group?.Name} is scheduled for multiple conflicting sessions on {first.Day} during {first.TimeSlot?.Name}.",
                    SuggestedAction = "Move one of the group sessions to a different time slot.",
                    AffectedGroupId = first.GroupId,
                    AffectedTimeSlotId = first.TimeSlotId,
                    DayOfWeek = first.Day.ToString(),
                    FirstScheduleEntryId = first.Id,
                    SecondScheduleEntryId = second.Id
                });
            }
        }

        // Single entry checks
        var instructorAvailabilities = await _db.InstructorAvailability.AsNoTracking().ToListAsync();
        var allowedTimeSlotIds = string.IsNullOrWhiteSpace(timetable.AllowedTimeSlotIds) ? new List<int>() : timetable.AllowedTimeSlotIds.Split(',').Select(x => int.TryParse(x, out var p) ? p : 0).Where(x => x > 0).ToList();

        var snapshots = await _db.TimetableGroupSnapshots.Where(s => s.TimetableId == timetableId).ToDictionaryAsync(s => s.StudentGroupId, s => s.StudentCountAtGeneration);

        foreach (var entry in entries)
        {
            // 4. Room Capacity Issue (Warning)
            if (entry.Group != null && entry.Room != null)
            {
                int expectedStudents = snapshots.TryGetValue(entry.GroupId, out var c) ? c : entry.Group.StudentsCount;
                if (entry.IsPractical && entry.TimetableLabSubgroupId != null && entry.TimetableLabSubgroup != null)
                {
                    expectedStudents = entry.TimetableLabSubgroup.StudentCount;
                }

                if (expectedStudents > entry.Room.Capacity)
                {
                    string groupDesc = entry.IsPractical && entry.TimetableLabSubgroup != null
                        ? $"Lab Subgroup {entry.TimetableLabSubgroup.Name}"
                        : $"Group {entry.Group.Name}";

                    newConflicts.Add(new ScheduleConflict
                    {
                        TimetableId = timetableId,
                        ConflictType = "RoomCapacityViolation",
                        Severity = "Warning",
                        Title = "Room capacity violation",
                        Description = $"{groupDesc} has {expectedStudents} students but Room {entry.Room.Name} capacity is {entry.Room.Capacity}.",
                        SuggestedAction = "Assign a larger room or reduce the expected group size.",
                        AffectedGroupId = entry.GroupId,
                        AffectedRoomId = entry.RoomId,
                        FirstScheduleEntryId = entry.Id
                    });
                }
            }

            // 5. Room Type Mismatch (Warning)
            if (entry.Course != null && entry.Room != null)
            {
                RoomType? expectedRoomType = entry.IsPractical ? entry.Course.PracticalRoomType : entry.Course.TheoryRoomType;
                if (expectedRoomType.HasValue && !RoomTypeHelper.IsCompatibleRoomType(expectedRoomType.Value, entry.Room.Type, entry.IsPractical))
                {
                    newConflicts.Add(new ScheduleConflict
                    {
                        TimetableId = timetableId,
                        ConflictType = "RoomTypeViolation",
                        Severity = "Warning",
                        Title = "Room type violation",
                        Description = $"Course {entry.Course.Code} ({(entry.IsPractical ? "Practical" : "Theory")}) requires {expectedRoomType} but is scheduled in a {entry.Room.Type} ({entry.Room.Name}).",
                        SuggestedAction = "Assign a room that matches the required session type.",
                        AffectedCourseId = entry.CourseId,
                        AffectedRoomId = entry.RoomId,
                        FirstScheduleEntryId = entry.Id
                    });
                }
            }

            // 6. Instructor Availability Conflict (Warning)
            if (timetable.RespectInstructorAvailability && entry.InstructorId.HasValue)
            {
                var instAvail = instructorAvailabilities.Where(a => a.InstructorId == entry.InstructorId).ToList();
                if (instAvail.Any()) // If they have availabilities set
                {
                    bool isAvail = instAvail.Any(a => a.Day == entry.Day && a.TimeSlotId == entry.TimeSlotId && a.IsAvailable);
                    if (!isAvail)
                    {
                        newConflicts.Add(new ScheduleConflict
                        {
                            TimetableId = timetableId,
                            ConflictType = "InstructorAvailabilityViolation",
                            Severity = "Warning",
                            Title = "Instructor availability violation",
                            Description = $"{entry.Instructor?.NameEn} is not marked as available on {entry.Day} at {entry.TimeSlot?.Name}.",
                            SuggestedAction = "Move the session to an available instructor time slot or update the instructor availability.",
                            AffectedInstructorId = entry.InstructorId,
                            AffectedTimeSlotId = entry.TimeSlotId,
                            DayOfWeek = entry.Day.ToString(),
                            FirstScheduleEntryId = entry.Id
                        });
                    }
                }
            }

            // 7. Invalid Day Conflict (Critical)
            if (!allowedDays.Contains(entry.Day))
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "InvalidDay",
                    Severity = "Critical",
                    Title = "Invalid day",
                    Description = $"A session is scheduled on {entry.Day}, which is not an allowed study day for this timetable.",
                    SuggestedAction = "Move the session to one of the allowed study days.",
                    FirstScheduleEntryId = entry.Id,
                    DayOfWeek = entry.Day.ToString()
                });
            }

            // 7.5. Invalid Time Slot Conflict (Critical)
            if (allowedTimeSlotIds.Any() && entry.TimeSlotId > 0 && !allowedTimeSlotIds.Contains(entry.TimeSlotId))
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "InvalidTimeSlot",
                    Severity = "Critical",
                    Title = "Invalid time slot",
                    Description = $"A session is scheduled during {entry.TimeSlot?.Name}, which is not an allowed time slot for this timetable.",
                    SuggestedAction = "Move the session to one of the allowed time slots.",
                    AffectedTimeSlotId = entry.TimeSlotId,
                    FirstScheduleEntryId = entry.Id,
                    DayOfWeek = entry.Day.ToString()
                });
            }

            // 8. Inactive Resource Conflict (Warning)
            var inactiveItems = new List<string>();
            if (entry.Course != null && !entry.Course.IsActive) inactiveItems.Add("Course");
            if (entry.Instructor != null && !entry.Instructor.IsActive) inactiveItems.Add("Instructor");
            if (entry.Room != null && !entry.Room.IsActive) inactiveItems.Add("Room");
            if (entry.Group != null && !entry.Group.IsActive) inactiveItems.Add("Group");

            if (inactiveItems.Any())
            {
                newConflicts.Add(new ScheduleConflict
                {
                    TimetableId = timetableId,
                    ConflictType = "InactiveResourceUsed",
                    Severity = "Warning",
                    Title = "Inactive resource used",
                    Description = $"This session uses inactive resources: {string.Join(", ", inactiveItems)}.",
                    SuggestedAction = "Activate the resource or replace it with an active one.",
                    FirstScheduleEntryId = entry.Id
                });
            }
        }

        // 9. Broken Consecutive Theory Block (Warning)
        var planItems = await _db.ProgramCoursePlanItems
            .AsNoTracking()
            .Where(p => p.ProgramId == timetable.ProgramId && p.SemesterId == timetable.SemesterId)
            .ToListAsync();

        var theoryEntries = entries.Where(e => !e.IsPractical && e.Course != null).ToList();
        var theoryCourseGroups = theoryEntries.GroupBy(e => new { e.CourseId, e.GroupId });

        var timeSlots = await _db.TimeSlots.AsNoTracking().OrderBy(t => t.StartTime).ToListAsync();

        foreach (var g in theoryCourseGroups)
        {
            var gEntries = g.ToList();
            if (gEntries.Count != 2) continue; // We only care about pairs for 3-hour courses

            var courseId = g.Key.CourseId;
            var planItem = planItems.FirstOrDefault(p => p.CourseId == courseId);
            var course = gEntries.First().Course;
            
            if (course != null)
            {
                int theoryHours = (planItem?.LectureHours ?? course.LectureHours) + (planItem?.TutorialHours ?? course.TutorialHours);
                if (theoryHours == 3)
                {
                    var e1 = gEntries[0];
                    var e2 = gEntries[1];

                    if (e1.Day != e2.Day || e1.RoomId != e2.RoomId || e1.InstructorId != e2.InstructorId)
                    {
                        newConflicts.Add(new ScheduleConflict
                        {
                            TimetableId = timetableId,
                            ConflictType = "BrokenConsecutiveBlock",
                            Severity = "Warning",
                            Title = "Broken consecutive block",
                            Description = $"Course {e1.Course?.Code} requires a consecutive 3-hour theory block, but its sessions for Group {e1.Group?.Name} are split across different days, rooms, or instructors.",
                            SuggestedAction = "Move the sessions to be consecutive on the same day with the same room and instructor.",
                            AffectedCourseId = courseId,
                            AffectedGroupId = g.Key.GroupId,
                            FirstScheduleEntryId = e1.Id,
                            SecondScheduleEntryId = e2.Id
                        });
                        continue;
                    }

                    var t1 = timeSlots.FirstOrDefault(t => t.Id == e1.TimeSlotId);
                    var t2 = timeSlots.FirstOrDefault(t => t.Id == e2.TimeSlotId);

                    if (t1 != null && t2 != null)
                    {
                        var first = t1.StartTime <= t2.StartTime ? t1 : t2;
                        var second = t1.StartTime <= t2.StartTime ? t2 : t1;

                        if (first.EndTime != second.StartTime)
                        {
                            newConflicts.Add(new ScheduleConflict
                            {
                                TimetableId = timetableId,
                                ConflictType = "BrokenConsecutiveBlock",
                                Severity = "Warning",
                                Title = "Broken consecutive block",
                                Description = $"Course {e1.Course?.Code} requires a consecutive 3-hour theory block, but there is a gap between its sessions for Group {e1.Group?.Name}.",
                                SuggestedAction = "Move the sessions to be exactly consecutive without a gap.",
                                AffectedCourseId = courseId,
                                AffectedGroupId = g.Key.GroupId,
                                FirstScheduleEntryId = e1.Id,
                                SecondScheduleEntryId = e2.Id
                            });
                        }
                    }
                }
            }
        }

        // Transactionally replace existing unresolved/ignored conflicts or just delete old ones
        // The safest logic here for Regenerate:
        // Delete all conflicts for this Timetable and insert new ones. BUT we lose "Resolved/Ignored" states if Regenerate happens.
        // Wait, the requirement says:
        // "عند التوليد يتم حذف التعارضات القديمة لنفس Timetable أو تحديثها حسب الأسهل والأكثر أمانًا."
        // Let's delete all and insert new.

        int markedCount = 0;
        int clearedCount = 0;

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var existing = await _db.ScheduleConflicts.Where(c => c.TimetableId == timetableId || 
                 (c.FirstScheduleEntry != null && c.FirstScheduleEntry.TimetableId == timetableId) ||
                 (c.SecondScheduleEntry != null && c.SecondScheduleEntry.TimetableId == timetableId)).ToListAsync();
            _db.ScheduleConflicts.RemoveRange(existing);
            await _db.SaveChangesAsync();

            if (newConflicts.Any())
            {
                await _db.ScheduleConflicts.AddRangeAsync(newConflicts);
                await _db.SaveChangesAsync();
            }

            // Sync HasConflict on ScheduleEntries
            var entriesToSync = await _db.ScheduleEntries.Where(e => e.TimetableId == timetableId).ToListAsync();
            var conflictEntryIds = newConflicts
                .SelectMany(c => new[] { c.FirstScheduleEntryId, c.SecondScheduleEntryId })
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToHashSet();

            foreach (var e in entriesToSync)
            {
                bool shouldHaveConflict = conflictEntryIds.Contains(e.Id);
                if (e.HasConflict && !shouldHaveConflict)
                {
                    e.HasConflict = false;
                    clearedCount++;
                }
                else if (!e.HasConflict && shouldHaveConflict)
                {
                    e.HasConflict = true;
                    markedCount++;
                }
            }
            await _db.SaveChangesAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        var summary = await GetConflictSummaryAsync(timetableId);
        summary.EntriesMarkedWithConflict = markedCount;
        summary.EntriesClearedFromConflict = clearedCount;
        return summary;
    }

    public async Task<List<ScheduleConflict>> GetConflictsByTimetableAsync(int timetableId)
    {
        return await _db.ScheduleConflicts
            .Include(c => c.AffectedCourse)
            .Include(c => c.AffectedInstructor)
            .Include(c => c.AffectedRoom)
            .Include(c => c.AffectedGroup)
            .Include(c => c.AffectedTimeSlot)
            .Include(c => c.ResolvedByUser)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.Course)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.Instructor)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.Room)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.Group)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.TimeSlot)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.TimetableLabSubgroup)
            .Include(c => c.FirstScheduleEntry).ThenInclude(e => e.Timetable)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.Course)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.Instructor)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.Room)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.Group)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.TimeSlot)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.TimetableLabSubgroup)
            .Include(c => c.SecondScheduleEntry).ThenInclude(e => e.Timetable)
            .AsNoTracking()
            .Where(c => c.TimetableId == timetableId && c.Status != "Archived")
            .OrderByDescending(c => c.Status == "Pending")
            .ThenByDescending(c => c.Severity == "Critical")
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<TimetableConflictListVm>> GetTimetablesWithConflictsAsync()
    {
        var raw = await _db.ScheduleConflicts
            .AsNoTracking()
            .Include(c => c.Timetable)
            .ThenInclude(t => t!.Semester)
            .Include(c => c.Timetable)
            .ThenInclude(t => t!.Program)
            .GroupBy(c => c.Timetable)
            .Select(g => new TimetableConflictListVm
            {
                TimetableId = g.Key!.Id,
                TimetableName = g.Key.Name,
                SemesterName = g.Key.Semester!.NameEn,
                ProgramName = g.Key.Program != null ? g.Key.Program.NameEn : "N/A",
                Status = g.Key.Status.ToString(),
                CriticalConflicts = g.Count(c => c.Severity == "Critical"),
                WarningConflicts = g.Count(c => c.Severity == "Warning"),
                PendingCount = g.Count(c => c.Status == "Pending"),
                ResolvedCount = g.Count(c => c.Status == "Resolved" || c.Status == "Ignored"),
                LastChecked = g.Max(c => c.CreatedAt)
            })
            .ToListAsync();

        return raw.OrderByDescending(x => x.PendingCount > 0).ThenByDescending(x => x.CriticalConflicts).ToList();
    }

    public async Task MarkConflictResolvedAsync(int conflictId, string resolutionNote, int resolvedByUserId)
    {
        var conflict = await _db.ScheduleConflicts.FindAsync(conflictId);
        if (conflict != null)
        {
            conflict.Status = "Resolved";
            conflict.ResolutionNote = resolutionNote;
            conflict.ResolvedByUserId = resolvedByUserId;
            conflict.ResolvedAt = DateTime.UtcNow;
            conflict.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }

    public async Task MarkConflictIgnoredAsync(int conflictId, string note, int resolvedByUserId)
    {
        var conflict = await _db.ScheduleConflicts.FindAsync(conflictId);
        if (conflict != null)
        {
            conflict.Status = "Ignored";
            conflict.ResolutionNote = note;
            conflict.ResolvedByUserId = resolvedByUserId;
            conflict.ResolvedAt = DateTime.UtcNow;
            conflict.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }

    public async Task ReopenConflictAsync(int conflictId)
    {
        var conflict = await _db.ScheduleConflicts.FindAsync(conflictId);
        if (conflict != null)
        {
            conflict.Status = "Pending";
            conflict.ResolutionNote = null;
            conflict.ResolvedByUserId = null;
            conflict.ResolvedAt = null;
            conflict.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }

    public async Task<ScheduleConflictSummaryVm> GetConflictSummaryAsync(int timetableId)
    {
        var conflicts = await _db.ScheduleConflicts.AsNoTracking().Where(c => c.TimetableId == timetableId).ToListAsync();
        return new ScheduleConflictSummaryVm
        {
            TotalConflicts = conflicts.Count,
            PendingCount = conflicts.Count(c => c.Status == "Pending"),
            PendingCriticalCount = conflicts.Count(c => c.Status == "Pending" && c.Severity == "Critical"),
            PendingWarningCount = conflicts.Count(c => c.Status == "Pending" && c.Severity == "Warning"),
            CriticalCount = conflicts.Count(c => c.Severity == "Critical"),
            WarningCount = conflicts.Count(c => c.Severity == "Warning"),
            InfoCount = conflicts.Count(c => c.Severity == "Info"),
            ResolvedCount = conflicts.Count(c => c.Status == "Resolved"),
            IgnoredCount = conflicts.Count(c => c.Status == "Ignored")
        };
    }
}
