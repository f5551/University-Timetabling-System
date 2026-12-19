using System;
using System.Collections.Generic;
using System.Linq;
using UniversityTimetablingSystem.Domain.Entities;
using System.Text.Json;
using UniversityTimetablingSystem.Application.DTOs.Timetable;
using UniversityTimetablingSystem.Domain.Enums;
namespace UniversityTimetablingSystem.SchedulingEngine;

public class GenerationOptions
{
    public int TimetableId { get; set; }
    public int SemesterId { get; set; }
    public int? ProgramId { get; set; }
    public List<DayOfWeekEnum> WorkingDays { get; set; } = new()
    {
        DayOfWeekEnum.Saturday, DayOfWeekEnum.Sunday, DayOfWeekEnum.Monday,
        DayOfWeekEnum.Tuesday, DayOfWeekEnum.Wednesday, DayOfWeekEnum.Thursday
    };
    public List<int>? AllowedTimeSlotIds { get; set; }
    public List<int>? SelectedGroupIds { get; set; }
    
    public int MaxHoursPerGroupPerDay { get; set; } = 6;
    public bool RespectInstructorAvailability { get; set; } = true;
    public bool RespectRoomCapacity { get; set; } = true;
    public bool RespectRoomType { get; set; } = true;
    public bool PreferMorningSlots { get; set; } = false;
    public bool RespectRoomFeatures { get; set; } = false;
    public bool AllowUnassignedInstructor { get; set; } = true;
    public bool AllowFallbackDepartmentInstructor { get; set; } = false;
    public bool IncludeUnlinkedCoursesForAllProgramGroups { get; set; } = false;
    
    // For missing sessions mode
    public List<ScheduleEntry> ExistingEntries { get; set; } = new();
    
    public Dictionary<string, string> GloballyReservedRoomSlots { get; set; } = new();
    public Dictionary<string, string> GloballyReservedInstructorSlots { get; set; } = new();
    public Dictionary<string, string> GloballyReservedGroupSlots { get; set; } = new();
    public Dictionary<string, string> GloballyReservedSubgroupSlots { get; set; } = new();

    public IReadOnlyList<TimetableLabSubgroup> LabSubgroups { get; set; } = new List<TimetableLabSubgroup>();
}

public class GenerationResult
{
    public List<ScheduleEntry> Entries { get; set; } = new();
    public int Conflicts { get; set; }
    public int Unscheduled { get; set; }
    public int TotalRequiredSessions { get; set; }
    public int? GenerationRunId { get; set; }
    public List<string> Diagnostics { get; set; } = new();
    public List<UnscheduledSessionResultDto> UnscheduledSessions { get; set; } = new();
}

public class UnscheduledSessionResultDto
{
    public int? CourseId { get; set; }
    public string? CourseCode { get; set; }
    public string? CourseName { get; set; }
    public int? StudentGroupId { get; set; }
    public string? StudentGroupCode { get; set; }
    public string? StudentGroupName { get; set; }
    
    public int? TimetableLabSubgroupId { get; set; }
    public string? TimetableLabSubgroupName { get; set; }

    public int? InstructorId { get; set; }
    public string? InstructorName { get; set; }
    public string SessionType { get; set; } = "Unknown";
    public int SessionIndex { get; set; }
    public string? RequiredRoomType { get; set; }
    public string FailureReasonCode { get; set; } = "Unknown";
    public string FailureReasonTitle { get; set; } = "Unknown";
    public string? FailureReasonDetails { get; set; }
    public int TriedDaysCount { get; set; }
    public int TriedTimeSlotsCount { get; set; }
    public int TriedRoomsCount { get; set; }
    public int TriedInstructorsCount { get; set; }
}

public class ProtectedConsecutiveWindow
{
    public string OwnerSessionKey { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseCode { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int InstructorId { get; set; }
    public string InstructorName { get; set; } = string.Empty;
    public DayOfWeekEnum Day { get; set; }
    public int FirstSlotId { get; set; }
    public int SecondSlotId { get; set; }
    public int PreferredRoomId { get; set; }
    public List<int> CompatibleAlternativeRoomIds { get; set; } = new();
    public string Status { get; set; } = "Reserved"; // Reserved, UsedByOwner, ViolatedByPractical, Released, Unavailable
    public string? ViolationDetails { get; set; }
    public string LogicalSessionKey { get; set; } = string.Empty;
}

// Allowed gap between consecutive slots (minutes)
internal static class ConsecutivePolicy
{
    public const double AllowedGapMinutes = 15.0;
    public const double DurationToleranceMinutes = 1.0;
}

public class Scheduler
{
    internal sealed class SessionDemand
    {
        public string LogicalSessionKey { get; init; } = "";
        public int SessionOrdinal { get; init; }
        public int CourseId { get; init; }
        public int GroupId { get; init; }
        public int? SubgroupId { get; init; }
        public int? InstructorId { get; init; }
        public string SessionType { get; init; } = "";
    }
    private void ReconstructLegacyBlocks(List<ScheduleEntry> entries, IReadOnlyList<TimeSlot> timeSlots, IReadOnlyList<CourseOffering> offerings)
    {
        var grouped = entries.GroupBy(e => new { e.TimetableId, e.CourseId, e.GroupId, e.TimetableLabSubgroupId, e.InstructorId, e.IsPractical, e.Day }).ToList();
        foreach (var g in grouped)
        {
            var dayEntries = g.OrderBy(e => timeSlots.FirstOrDefault(ts => ts.Id == e.TimeSlotId)?.OrderIndex ?? 0).ToList();
            var courseOffering = offerings.FirstOrDefault(o => o.Course.Id == g.Key.CourseId);
            bool isConsecutiveTheory = courseOffering != null && !g.Key.IsPractical && (courseOffering.LectureHours + courseOffering.TutorialHours == 3);
            
            int blockOrdinal = 1;
            for (int i = 0; i < dayEntries.Count; i++)
            {
                var entry = dayEntries[i];
                if (!string.IsNullOrEmpty(entry.LogicalSessionKey)) continue;

                if (isConsecutiveTheory)
                {
                    if (i < dayEntries.Count - 1)
                    {
                        var nextEntry = dayEntries[i + 1];
                        var ts1 = timeSlots.FirstOrDefault(ts => ts.Id == entry.TimeSlotId);
                        var ts2 = timeSlots.FirstOrDefault(ts => ts.Id == nextEntry.TimeSlotId);
                        
                        if (ts1 != null && ts2 != null)
                        {
                            double requiredMinutes = Math.Max(30, entry.DurationMinutes > 0 ? entry.DurationMinutes : 90) * 2;
                            if (IsValidConsecutivePair(ts1, ts2, requiredMinutes, ConsecutivePolicy.AllowedGapMinutes, out _, out _))
                            {
                                string legacyKey = $"legacy:valid:{entry.TimetableId}:{entry.CourseId}:{entry.GroupId}:{entry.TimetableLabSubgroupId ?? 0}:{entry.InstructorId ?? 0}:Theory:{blockOrdinal}";
                                entry.LogicalSessionKey = legacyKey;
                                nextEntry.LogicalSessionKey = legacyKey;
                                blockOrdinal++;
                                i++;
                                continue;
                            }
                        }
                    }
                    
                    // If we reach here while it's consecutive theory, it's an orphan/ambiguous block
                    entry.LogicalSessionKey = $"legacy:ambiguous:{entry.Id}";
                    blockOrdinal++;
                }
                else
                {
                    entry.LogicalSessionKey = $"legacy:valid:{entry.TimetableId}:{entry.CourseId}:{entry.GroupId}:{entry.TimetableLabSubgroupId ?? 0}:{entry.InstructorId ?? 0}:{(entry.IsPractical ? "Practical" : "Theory")}:{blockOrdinal}";
                    blockOrdinal++;
                }
            }
        }
    }

    public GenerationResult Generate(
        GenerationOptions options,
        IReadOnlyList<CourseOffering> offerings,
        IReadOnlyList<Group> groups,
        IReadOnlyList<Instructor> instructors,
        IReadOnlyList<Room> rooms,
        IReadOnlyList<TimeSlot> timeSlots,
        IReadOnlyList<InstructorAvailability> availability)
    {
        var result = new GenerationResult();
        result.Diagnostics.Add($"[DEBUG] Scheduler.Generate starting. AllowUnassignedInstructor = {options.AllowUnassignedInstructor}");
        
        var scheduled = new List<ScheduleEntry>();

        var roomBusy = new Dictionary<string, string>();
        var instructorBusy = new Dictionary<string, string>();
        var groupBusy = new Dictionary<string, string>();
        var subgroupBusy = new Dictionary<string, string>();
        var groupCourseDays = new HashSet<string>();
        var subgroupCourseDays = new HashSet<string>();
        var roomUsageCount = new Dictionary<int, int>();
        var instructorUsageCount = new Dictionary<int, int>();
        var instructorDayLoad = new Dictionary<string, int>();
        
        var groupDayLoad = new Dictionary<string, int>();
        var subgroupDayLoad = new Dictionary<string, int>();

        // Filter groups to the timetable's program and SelectedGroupIds
        var filteredGroups = options.ProgramId.HasValue
            ? groups.Where(g => g.ProgramId == options.ProgramId.Value).ToList()
            : groups.ToList();
            
        if (options.SelectedGroupIds != null && options.SelectedGroupIds.Any())
        {
            filteredGroups = filteredGroups.Where(g => options.SelectedGroupIds.Contains(g.Id)).ToList();
        }

        // Order: schedule more restricted courses first
        var orderedOfferings = offerings
            .OrderByDescending(o => o.PracticalHours > 0 ? 2 : (o.PracticalHours == 0 && (o.LectureHours + o.TutorialHours) == 3 ? 1 : 0)) // Practicals first, then 3-hour theory blocks
            .ThenByDescending(o => o.Course.CourseInstructors == null || o.Course.CourseInstructors.Count == 0 ? 1 : 0) // Courses with fewer available instructors
            .ThenByDescending(o => o.Course.AssignedInstructorId.HasValue ? 1 : 0) // Fixed instructor
            .ThenByDescending(o => (o.TheoryRoomType ?? o.Course.RequiredRoomType) == RoomType.Lab || (o.TheoryRoomType ?? o.Course.RequiredRoomType) == RoomType.Studio ? 1 : 0) // Specialized rooms
            .ThenByDescending(o => o.LectureHours + o.TutorialHours + o.PracticalHours) // Most sessions
            .ToList();

        var days = options.WorkingDays;
        if (days.Count == 0)
            days = new List<DayOfWeekEnum> { DayOfWeekEnum.Saturday, DayOfWeekEnum.Sunday, DayOfWeekEnum.Monday, DayOfWeekEnum.Tuesday, DayOfWeekEnum.Wednesday, DayOfWeekEnum.Thursday };

        // Filter time slots
        var activeTimeSlots = timeSlots.OrderBy(t => t.OrderIndex).ToList();
        if (options.AllowedTimeSlotIds != null && options.AllowedTimeSlotIds.Any())
        {
            activeTimeSlots = activeTimeSlots.Where(t => options.AllowedTimeSlotIds.Contains(t.Id)).ToList();
        }

        // Reconstruct legacy logical session keys using full ordered timeSlots
        ReconstructLegacyBlocks(options.ExistingEntries, timeSlots.OrderBy(t => t.OrderIndex).ToList(), orderedOfferings);

        // Pre-populate busy sets from existing entries to avoid overlaps
        string FormatCurrentConflict(Course? c, DayOfWeekEnum d, TimeSlot? s) => $"Current Timetable: {(c != null ? c.Code + " " + c.NameEn : "Session")} - {d} {(s != null ? s.Name : string.Empty)}";

        foreach (var entry in options.ExistingEntries)
        {
            var conflictStr = FormatCurrentConflict(offerings.FirstOrDefault(o => o.Course.Id == entry.CourseId)?.Course, entry.Day, timeSlots.FirstOrDefault(ts => ts.Id == entry.TimeSlotId));
            if (entry.RoomId > 0) 
            {
                roomBusy[$"{entry.RoomId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                if (!roomUsageCount.ContainsKey(entry.RoomId)) roomUsageCount[entry.RoomId] = 0;
                roomUsageCount[entry.RoomId]++;
            }
            if (entry.InstructorId > 0)
            {
                instructorBusy[$"{entry.InstructorId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                var instDayKey = $"{entry.InstructorId}-{entry.Day}";
                if (!instructorDayLoad.ContainsKey(instDayKey)) instructorDayLoad[instDayKey] = 0;
                instructorDayLoad[instDayKey]++;
                if (!instructorUsageCount.ContainsKey(entry.InstructorId.Value)) instructorUsageCount[entry.InstructorId.Value] = 0;
                instructorUsageCount[entry.InstructorId.Value]++;
            }
            if (entry.GroupId > 0) 
            {
                if (entry.TimetableLabSubgroupId > 0)
                {
                    var sg = options.LabSubgroups.FirstOrDefault(s => s.Id == entry.TimetableLabSubgroupId);
                    var seq = sg?.Sequence ?? entry.TimetableLabSubgroup?.Sequence;
                    if (seq.HasValue)
                    {
                        var subKey = $"{entry.GroupId}-Seq{seq.Value}-{entry.Day}";
                        if (!subgroupDayLoad.ContainsKey(subKey)) subgroupDayLoad[subKey] = 0;
                        subgroupDayLoad[subKey]++;
                        
                        subgroupBusy[$"{entry.GroupId}-Seq{seq.Value}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                        subgroupCourseDays.Add($"{entry.GroupId}-Seq{seq.Value}-{entry.Day}-{entry.CourseId}");
                    }
                    else
                    {
                        groupBusy[$"{entry.GroupId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                        groupCourseDays.Add($"{entry.GroupId}-{entry.Day}-{entry.CourseId}");
                    }
                }
                else
                {
                    var mainKey = $"{entry.GroupId}-{entry.Day}";
                    if (!groupDayLoad.ContainsKey(mainKey)) groupDayLoad[mainKey] = 0;
                    groupDayLoad[mainKey]++;
                    
                    groupBusy[$"{entry.GroupId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                    groupCourseDays.Add($"{entry.GroupId}-{entry.Day}-{entry.CourseId}");
                }
            }
        }



        var activeRooms = rooms.Where(r => r.IsActive && RoomTypeHelper.IsSchedulableRoomType(r.Type)).ToList();
        var activeInstructorIds = new HashSet<int>(instructors.Where(i => i.IsActive).Select(i => i.Id));

        // Phase 2C: Precalculate Group Load
        var groupRequiredSessions = new Dictionary<int, int>();
        var groupAvailableSlots = days.Count * activeTimeSlots.Count;
        foreach (var group in filteredGroups)
        {
            var groupOfferings = offerings.Where(o => o.EffectiveGroupIds.Contains(group.Id)).ToList();
            groupRequiredSessions[group.Id] = groupOfferings.Sum(o => 
                ((o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0) + 
                (o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0)
            );
        }
        // Phase 2D: Pre-Pass Protected Window Planning
        var protectedGroupSlots = new HashSet<string>();
        var protectedInstructorSlots = new HashSet<string>();
        var protectedRoomSlots = new HashSet<string>();
        var allProtectedWindows = new List<ProtectedConsecutiveWindow>();

        foreach (var o in orderedOfferings.Where(x => (x.LectureHours + x.TutorialHours) == 3))
        {
            var course = o.Course;
            var courseGroups = filteredGroups.Where(g => o.EffectiveGroupIds.Contains(g.Id)).ToList();
            var duration = Math.Max(30, course.SessionDurationMinutes > 0 ? course.SessionDurationMinutes : 90);
            var requiredRoomType = GetRequiredRoomType(o, false);

            foreach (var group in courseGroups)
            {
                // Has this group already scheduled this course theory manually?
                if (options.ExistingEntries.Any(e => e.CourseId == course.Id && e.GroupId == group.Id && !e.IsPractical))
                    continue;

                var instructorIds = o.Course.CourseInstructors?
                    .Where(ci => ci.SessionType == InstructorSessionType.Theory && activeInstructorIds.Contains(ci.InstructorId))
                    .Select(ci => ci.InstructorId)
                    .Distinct()
                    .ToList() ?? new List<int>();
                if (!instructorIds.Any() && o.Course.AssignedInstructorId.HasValue && activeInstructorIds.Contains(o.Course.AssignedInstructorId.Value))
                    instructorIds = new List<int> { o.Course.AssignedInstructorId.Value };
                if (!instructorIds.Any() && !options.AllowUnassignedInstructor) continue; 
                
                var instToTry = instructorIds.Any() ? instructorIds : new List<int> { -1 }; // -1 for unassigned

                var candidateRooms = activeRooms.Where(r =>
                    (!options.RespectRoomType || RoomTypeHelper.IsCompatibleRoomType(requiredRoomType, r.Type)) &&
                    (!options.RespectRoomCapacity || r.Capacity >= group.StudentsCount) &&
                    (!options.RespectRoomFeatures || !course.RequiresProjector || r.HasProjector) &&
                    (!options.RespectRoomFeatures || !course.RequiresComputers || r.HasComputers)).ToList();
                if (!candidateRooms.Any()) continue;

                var groupSubgroupsForPhase2D = options.LabSubgroups.Where(ls => ls.OriginalStudentGroupId == group.Id).ToList();

                ProtectedConsecutiveWindow? bestWindow = null;
                int bestScore = -int.MaxValue;

                foreach (var day in days)
                {
                    for (int s1 = 0; s1 < activeTimeSlots.Count - 1; s1++)
                    {
                        var slot1 = activeTimeSlots[s1];
                        var slot2 = activeTimeSlots[s1 + 1];

                        // True consecutive check using shared helper
                        double requiredBlockMinutes = duration * 2.0; // Two slots for a consecutive block
                        if (!IsValidConsecutivePair(slot1, slot2, requiredBlockMinutes, ConsecutivePolicy.AllowedGapMinutes, out _, out _))
                            continue;

                        var groupKey1 = $"{group.Id}-{day}-{slot1.Id}";
                        var groupKey2 = $"{group.Id}-{day}-{slot2.Id}";
                        if (groupBusy.ContainsKey(groupKey1) || groupBusy.ContainsKey(groupKey2)) continue;
                        if (protectedGroupSlots.Contains(groupKey1) || protectedGroupSlots.Contains(groupKey2)) continue;
                        if (options.GloballyReservedGroupSlots.ContainsKey($"{group.Id}_{(int)day}_{slot1.Id}") ||
                            options.GloballyReservedGroupSlots.ContainsKey($"{group.Id}_{(int)day}_{slot2.Id}")) continue;

                        bool anySubgroupBusy = false;
                        foreach (var ls in groupSubgroupsForPhase2D)
                        {
                            if (subgroupBusy.ContainsKey($"{group.Id}-Seq{ls.Sequence}-{day}-{slot1.Id}") ||
                                subgroupBusy.ContainsKey($"{group.Id}-Seq{ls.Sequence}-{day}-{slot2.Id}") ||
                                options.GloballyReservedSubgroupSlots.ContainsKey($"{group.Id}_Seq{ls.Sequence}_{(int)day}_{slot1.Id}") ||
                                options.GloballyReservedSubgroupSlots.ContainsKey($"{group.Id}_Seq{ls.Sequence}_{(int)day}_{slot2.Id}"))
                            {
                                anySubgroupBusy = true;
                                break;
                            }
                        }
                        if (anySubgroupBusy) continue;

                        var mainGroupKey = $"{group.Id}-{day}";
                        int currentDailySessions = groupDayLoad.TryGetValue(mainGroupKey, out var val) ? val : 0;
                        if (options.MaxHoursPerGroupPerDay > 0 && (currentDailySessions + 2) * (duration / 60.0) > options.MaxHoursPerGroupPerDay) continue;

                        int? selectedInst = null;
                        foreach (var instId in instToTry)
                        {
                            if (instId == -1)
                            {
                                selectedInst = -1;
                                break;
                            }
                            var instKey1 = $"{instId}-{day}-{slot1.Id}";
                            var instKey2 = $"{instId}-{day}-{slot2.Id}";
                            if (!instructorBusy.ContainsKey(instKey1) && !instructorBusy.ContainsKey(instKey2) &&
                                !protectedInstructorSlots.Contains(instKey1) && !protectedInstructorSlots.Contains(instKey2) &&
                                !options.GloballyReservedInstructorSlots.ContainsKey($"{instId}_{(int)day}_{slot1.Id}") &&
                                !options.GloballyReservedInstructorSlots.ContainsKey($"{instId}_{(int)day}_{slot2.Id}"))
                            {
                                bool isInstAvailable1 = !options.RespectInstructorAvailability ||
                                                       availability.Any(a => a.InstructorId == instId && a.Day == day && a.TimeSlotId == slot1.Id && a.IsAvailable);
                                bool isInstAvailable2 = !options.RespectInstructorAvailability ||
                                                       availability.Any(a => a.InstructorId == instId && a.Day == day && a.TimeSlotId == slot2.Id && a.IsAvailable);
                                
                                if (isInstAvailable1 && isInstAvailable2)
                                {
                                    selectedInst = instId;
                                    break;
                                }
                            }
                        }
                        if (selectedInst == null) continue;

                        var validRooms = new List<int>();
                        int? preferredRoom = null;
                        foreach (var room in candidateRooms)
                        {
                            var roomKey1 = $"{room.Id}-{day}-{slot1.Id}";
                            var roomKey2 = $"{room.Id}-{day}-{slot2.Id}";
                            if (!roomBusy.ContainsKey(roomKey1) && !roomBusy.ContainsKey(roomKey2) &&
                                !protectedRoomSlots.Contains(roomKey1) && !protectedRoomSlots.Contains(roomKey2) &&
                                !options.GloballyReservedRoomSlots.ContainsKey($"{room.Id}_{(int)day}_{slot1.Id}") &&
                                !options.GloballyReservedRoomSlots.ContainsKey($"{room.Id}_{(int)day}_{slot2.Id}"))
                            {
                                validRooms.Add(room.Id);
                                if (preferredRoom == null) preferredRoom = room.Id;
                            }
                        }
                        if (preferredRoom == null) continue;

                        int score = 0;
                        if (options.PreferMorningSlots) score += (24 * 60 - (int)slot1.StartTime.TotalMinutes);
                        score -= (currentDailySessions * 10);

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestWindow = new ProtectedConsecutiveWindow
                            {
                                OwnerSessionKey = $"{course.Id}:{group.Id}:0:{(selectedInst == -1 ? 0 : selectedInst.Value)}:Theory:1",
                                LogicalSessionKey = $"{course.Id}:{group.Id}:0:{(selectedInst == -1 ? 0 : selectedInst.Value)}:Theory:1",
                                CourseId = course.Id,
                                CourseCode = course.Code,
                                GroupId = group.Id,
                                GroupName = group.Name,
                                InstructorId = selectedInst == -1 ? 0 : selectedInst.Value,
                                InstructorName = instructors.FirstOrDefault(i => i.Id == selectedInst)?.NameEn ?? "TBA",
                                Day = day,
                                FirstSlotId = slot1.Id,
                                SecondSlotId = slot2.Id,
                                PreferredRoomId = preferredRoom.Value,
                                CompatibleAlternativeRoomIds = validRooms,
                                Status = "Reserved"
                            };
                        }
                    }
                }

                if (bestWindow != null)
                {
                    allProtectedWindows.Add(bestWindow);
                    protectedGroupSlots.Add($"{bestWindow.GroupId}-{bestWindow.Day}-{bestWindow.FirstSlotId}");
                    protectedGroupSlots.Add($"{bestWindow.GroupId}-{bestWindow.Day}-{bestWindow.SecondSlotId}");
                    if (bestWindow.InstructorId > 0)
                    {
                        protectedInstructorSlots.Add($"{bestWindow.InstructorId}-{bestWindow.Day}-{bestWindow.FirstSlotId}");
                        protectedInstructorSlots.Add($"{bestWindow.InstructorId}-{bestWindow.Day}-{bestWindow.SecondSlotId}");
                    }
                    protectedRoomSlots.Add($"{bestWindow.PreferredRoomId}-{bestWindow.Day}-{bestWindow.FirstSlotId}");
                    protectedRoomSlots.Add($"{bestWindow.PreferredRoomId}-{bestWindow.Day}-{bestWindow.SecondSlotId}");
                }
            }
        }

        var allDemands = new Dictionary<string, Queue<SessionDemand>>();
        foreach (var o in orderedOfferings)
        {
            var course = o.Course;
            var courseGroups = filteredGroups.Where(g => o.EffectiveGroupIds.Contains(g.Id)).ToList();
            var theorySessions = (o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0;
            var labSessions = o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0;
            
            foreach (var group in courseGroups)
            {
                var groupExistingEntries = options.ExistingEntries.Where(e => e.CourseId == course.Id && e.GroupId == group.Id).ToList();
                bool isConsecutiveTheory = (o.LectureHours + o.TutorialHours) == 3;
                int existingTheoryCount = groupExistingEntries
                    .Where(e => !e.IsPractical)
                    .Select(e => !string.IsNullOrEmpty(e.LogicalSessionKey) ? e.LogicalSessionKey : $"entry:{e.Id}:{e.Day}:{e.TimeSlotId}")
                    .Distinct()
                    .Count();
                int requiredTheoryLogicalSessions = isConsecutiveTheory ? 1 : Math.Max(0, theorySessions);
                int actualTheoryCount = Math.Max(0, requiredTheoryLogicalSessions - existingTheoryCount);

                var theoryInst = course.CourseInstructors?.Where(ci => ci.SessionType == InstructorSessionType.Theory).Select(ci => ci.InstructorId).FirstOrDefault();
                var pracInst = course.CourseInstructors?.Where(ci => ci.SessionType == InstructorSessionType.Practical).Select(ci => ci.InstructorId).FirstOrDefault();

                string theoryQueueKey = $"{course.Id}:{group.Id}:Theory";
                allDemands[theoryQueueKey] = new Queue<SessionDemand>();
                for (int i = 0; i < actualTheoryCount; i++)
                {
                    var key = $"{course.Id}:{group.Id}:0:{theoryInst ?? 0}:Theory:{i + 1}";
                    allDemands[theoryQueueKey].Enqueue(new SessionDemand { CourseId = course.Id, GroupId = group.Id, InstructorId = theoryInst, SessionType = "Theory", SessionOrdinal = i + 1, LogicalSessionKey = key });
                }
                
                string labQueueKeyBase = $"{course.Id}:{group.Id}:Practical";
                var groupLabSubgroups = options.LabSubgroups.Where(ls => ls.CourseId == course.Id && ls.OriginalStudentGroupId == group.Id).ToList();
                if (groupLabSubgroups.Any())
                {
                    foreach (var sub in groupLabSubgroups)
                    {
                        int existingSubLabCount = groupExistingEntries.Count(e => e.IsPractical && e.TimetableLabSubgroupId == sub.Id);
                        int remainingSubLab = Math.Max(0, labSessions - existingSubLabCount);
                        string labSubQueueKey = $"{labQueueKeyBase}:{sub.Id}";
                        allDemands[labSubQueueKey] = new Queue<SessionDemand>();
                        for (int i = 0; i < remainingSubLab; i++)
                        {
                            var key = $"{course.Id}:{group.Id}:{sub.Id}:{sub.PracticalInstructorId ?? pracInst ?? 0}:Practical:{i + 1}";
                            allDemands[labSubQueueKey].Enqueue(new SessionDemand { CourseId = course.Id, GroupId = group.Id, SubgroupId = sub.Id, InstructorId = sub.PracticalInstructorId ?? pracInst, SessionType = "Practical", SessionOrdinal = i + 1, LogicalSessionKey = key });
                        }
                    }
                }
                else
                {
                    int existingLabCount = groupExistingEntries.Count(e => e.IsPractical && e.TimetableLabSubgroupId == null);
                    int remainingLab = Math.Max(0, labSessions - existingLabCount);
                    string labSubQueueKey = $"{labQueueKeyBase}:0";
                    allDemands[labSubQueueKey] = new Queue<SessionDemand>();
                    for (int i = 0; i < remainingLab; i++)
                    {
                        var key = $"{course.Id}:{group.Id}:0:{pracInst ?? 0}:Practical:{i + 1}";
                        allDemands[labSubQueueKey].Enqueue(new SessionDemand { CourseId = course.Id, GroupId = group.Id, InstructorId = pracInst, SessionType = "Practical", SessionOrdinal = i + 1, LogicalSessionKey = key });
                    }
                }
            }
        }

        for (int pass = 1; pass <= 3; pass++)
        {
            foreach (var o in orderedOfferings)
            {
                var course = o.Course;
                // Groups linked to this course via CourseGroups
                var courseGroups = filteredGroups.Where(g => o.EffectiveGroupIds.Contains(g.Id)).ToList();

                var theorySessions = (o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0;
                var labSessions = o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0;
                var duration = Math.Max(30, course.SessionDurationMinutes > 0 ? course.SessionDurationMinutes : 90);
                var totalCourseSessions = theorySessions + labSessions;
                bool isConsecutiveTheory = ((o.LectureHours + o.TutorialHours) == 3);

                if (!courseGroups.Any())
                {
                    if (pass == 1) // Only do this once
                    {
                        for (var i = 0; i < totalCourseSessions; i++)
                        {
                            result.TotalRequiredSessions++;
                            AddUnscheduled(result, course, null, null, i < theorySessions ? "Theory" : "Practical",
                                i < theorySessions ? i + 1 : i - theorySessions + 1,
                                GetRequiredRoomType(o, i >= theorySessions),
                                "NoLinkedGroups",
                                "No linked groups",
                                $"Course {course.Code} has no linked student groups and will be excluded from generation.",
                                days.Count, activeTimeSlots.Count, 0, 0, null);
                        }
                    }
                    continue;
                }

                foreach (var group in courseGroups)
                {
                    if (pass == 1)
                    {
                        result.Diagnostics.Add($"Diagnostic: {course.Code} for Group {group.Code} requires {theorySessions} Theory and {labSessions} Practical sessions.");
                    }

                    var groupExistingEntries = options.ExistingEntries.Where(e => e.CourseId == course.Id && e.GroupId == group.Id).ToList();
                    int existingTheoryCount = groupExistingEntries
                        .Where(e => !e.IsPractical)
                        .Select(e => !string.IsNullOrEmpty(e.LogicalSessionKey) ? e.LogicalSessionKey : $"entry:{e.Id}:{e.Day}:{e.TimeSlotId}")
                        .Distinct()
                        .Count();
                    int requiredTheoryLogicalSessions = isConsecutiveTheory ? 1 : Math.Max(0, theorySessions);
                    int remainingTheory = Math.Max(0, requiredTheoryLogicalSessions - existingTheoryCount);
                    int remainingLab = Math.Max(0, labSessions - groupExistingEntries.Count(e => e.IsPractical && e.TimetableLabSubgroupId == null));

                    bool groupHasPending3HourTheory = pass == 1 && orderedOfferings.Any(o2 => 
                        o2.EffectiveGroupIds.Contains(group.Id) && 
                        ((o2.LectureHours + o2.TutorialHours) == 3) &&
                        !options.ExistingEntries.Any(e => e.CourseId == o2.Course.Id && e.GroupId == group.Id && !e.IsPractical));

                    void ScheduleSessions(int count, bool isLab, TimetableLabSubgroup? subgroup = null)
                    {
                        bool isConsecutiveBlock = isConsecutiveTheory && !isLab;
                        int actualCount = isConsecutiveBlock ? Math.Min(1, count) : count;
                        
                        string qKey = isLab ? (subgroup != null ? $"{course.Id}:{group.Id}:Practical:{subgroup.Id}" : $"{course.Id}:{group.Id}:Practical:0") : $"{course.Id}:{group.Id}:Theory";
                        var demandsQ = allDemands.ContainsKey(qKey) ? allDemands[qKey] : new Queue<SessionDemand>();
                        var demandsToSchedule = new List<SessionDemand>();
                        for (int i = 0; i < actualCount; i++)
                        {
                            if (demandsQ.Count > 0) demandsToSchedule.Add(demandsQ.Dequeue());
                        }

                        for (int i = 0; i < demandsToSchedule.Count; i++)
                        {
                            var currentDemand = demandsToSchedule[i];

                        result.TotalRequiredSessions++;
                        var placed = false;
                        var triedDays = new HashSet<DayOfWeekEnum>();
                        var triedSlots = new HashSet<int>();
                        var triedRooms = new HashSet<int>();
                        var triedInstructors = new HashSet<int>();
                        
                        var sawInstructorCandidate = false;
                        var sawInstructorHasNoRecords = false;
                        var sawInstructorAvailable = false;
                        var sawInstructorBusy = false;
                        var instructorConflicts = new HashSet<string>();
                        var roomConflicts = new HashSet<string>();
                        
                        var targetSessionType = isLab ? UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical : UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory;
                        var sessionInstructors = course.CourseInstructors?.Where(ci => ci.SessionType == targetSessionType).Select(ci => ci.InstructorId).ToList() ?? new List<int>();

                        bool hasFormalAssignments = sessionInstructors.Any() || (isLab && subgroup != null && subgroup.PracticalInstructorId.HasValue);
                        bool isTbaMode = !hasFormalAssignments && options.AllowUnassignedInstructor;
                        
                        if (isTbaMode)
                        {
                            sawInstructorCandidate = true;
                            sawInstructorAvailable = true;
                        }

                        List<Instructor> candidateInstructors = new();
                        if (hasFormalAssignments)
                        {
                            if (isLab && subgroup != null && subgroup.PracticalInstructorId.HasValue)
                            {
                                candidateInstructors = instructors.Where(inst => inst.IsActive && inst.Id == subgroup.PracticalInstructorId.Value).ToList();
                            }
                            else
                            {
                                candidateInstructors = instructors.Where(inst => inst.IsActive && sessionInstructors.Contains(inst.Id)).ToList();
                            }
                        }
                        else if (!isTbaMode && options.AllowFallbackDepartmentInstructor)
                        {
                            candidateInstructors = instructors
                                .Where(inst => inst.IsActive && (inst.DepartmentId == null || course.CoursePrograms.Any(cp => cp.Program != null && inst.DepartmentId == cp.Program.DepartmentId) || !course.CoursePrograms.Any()))
                                .ToList();
                        }
                        
                        List<Instructor> instructorsWithRecords = new();
                        if (!isTbaMode)
                        {
                            foreach (var inst in candidateInstructors) triedInstructors.Add(inst.Id);
                            if (candidateInstructors.Any()) sawInstructorCandidate = true;
                            
                            instructorsWithRecords = candidateInstructors.Where(inst => availability.Any(a => a.InstructorId == inst.Id)).ToList();
                            if (options.RespectInstructorAvailability && candidateInstructors.Any() && !instructorsWithRecords.Any()) 
                            {
                                sawInstructorHasNoRecords = true;
                            }
                        }
                        
                        var requiredType = isLab ? (o.PracticalRoomType ?? RoomType.Lab) : (o.TheoryRoomType ?? course.RequiredRoomType ?? RoomType.LectureHall);
                        if (isLab && (requiredType == RoomType.LectureHall || requiredType == RoomType.Auditorium))
                        {
                            requiredType = RoomType.Lab;
                        }
                        var requiredRoomTypeStr = requiredType.ToString();

                        int activeTypeRoomsCount = 0;
                        int activeCapacityRoomsCount = 0;
                        int activeFeatureRoomsCount = 0;

                        var sawRoomBusy = false;
                        var sawGroupBusy = false;
                        var sawGroupCourseDayLimit = false;

                        // Evaluate global room constraints OUTSIDE the day/slot loop
                        var typedRooms = activeRooms;
                        if (options.RespectRoomType)
                        {
                            typedRooms = typedRooms.Where(r => RoomTypeHelper.IsCompatibleRoomType(requiredType, r.Type)).ToList();
                        }
                        var sawRoomTypeMatch = !options.RespectRoomType || typedRooms.Any();
                        activeTypeRoomsCount = typedRooms.Count;

                        int studentsCount = subgroup?.StudentCount ?? group.StudentsCount;

                        var capacityRooms = typedRooms
                            .Where(r => !options.RespectRoomCapacity || r.Capacity >= studentsCount)
                            .ToList();
                        var sawRoomCapacityMatch = !options.RespectRoomCapacity || capacityRooms.Any();
                        activeCapacityRoomsCount = capacityRooms.Count;

                        var feasibleRoomsGlobal = capacityRooms
                            .Where(r => !options.RespectRoomFeatures || (!course.RequiresProjector || r.HasProjector))
                            .Where(r => !options.RespectRoomFeatures || (!course.RequiresComputers || r.HasComputers))
                            .ToList();
                        
                        var sawRoomFeatureMismatch = capacityRooms.Any() && !feasibleRoomsGlobal.Any();
                        var sawRoomSuitable = feasibleRoomsGlobal.Any();
                        activeFeatureRoomsCount = feasibleRoomsGlobal.Count;
                        
                        foreach (var roomCandidate in feasibleRoomsGlobal) triedRooms.Add(roomCandidate.Id);

                        var candidates = new List<ScheduleCandidate>();
                        var instructorDiagnostics = new Dictionary<int, List<string>>();
                        foreach (var inst in candidateInstructors) instructorDiagnostics[inst.Id] = new List<string>();

                        var diagMatrix = new SessionDiagnosticMatrix();
                        diagMatrix.Summary.MatchingLabsCount = feasibleRoomsGlobal.Count;

                        int evaluatedSlots = 0;
                        int failedByGroup = 0;
                        int failedByInstructor = 0;
                        int failedByRoom = 0;

                        var orderedCombinations = new List<(DayOfWeekEnum Day, TimeSlot Slot, TimeSlot? NextSlot, bool IsOwned)>();
                        ProtectedConsecutiveWindow? ownedWindow = null;
                        if (pass == 2 && isConsecutiveBlock)
                        {
                            ownedWindow = allProtectedWindows.FirstOrDefault(w => w.Status == "Reserved" && w.CourseId == course.Id && w.GroupId == group.Id);
                            if (ownedWindow != null)
                            {
                                var ownedSlot = activeTimeSlots.FirstOrDefault(s => s.Id == ownedWindow.FirstSlotId);
                                var ownedNextSlot = activeTimeSlots.FirstOrDefault(s => s.Id == ownedWindow.SecondSlotId);
                                if (ownedSlot != null && ownedNextSlot != null)
                                {
                                    orderedCombinations.Add((ownedWindow.Day, ownedSlot, ownedNextSlot, true));
                                }
                            }
                        }

                        var orderedActiveSlots = activeTimeSlots.OrderBy(s => s.OrderIndex).ThenBy(s => s.StartTime).ToList();
                        foreach (var d in days)
                        {
                            for (int slotIdx = 0; slotIdx < orderedActiveSlots.Count; slotIdx++)
                            {
                                var s = orderedActiveSlots[slotIdx];
                                TimeSlot? ns = null;
                                if (isConsecutiveBlock)
                                {
                                    if (slotIdx + 1 >= orderedActiveSlots.Count) continue;
                                    ns = orderedActiveSlots[slotIdx + 1];
                                    double requiredBlockMinutes = duration * 2.0;
                                    if (!IsValidConsecutivePair(s, ns, requiredBlockMinutes, ConsecutivePolicy.AllowedGapMinutes, out _, out _))
                                        continue;
                                }
                                
                                if (ownedWindow != null && d == ownedWindow.Day && s.Id == ownedWindow.FirstSlotId) continue;
                                orderedCombinations.Add((d, s, ns, false));
                            }
                        }

                        foreach (var combo in orderedCombinations)
                        {
                            var day = combo.Day;
                            var slot = combo.Slot;
                            var nextSlot = combo.NextSlot;
                            var isOwned = combo.IsOwned;
                            
                            triedDays.Add(day);

                                triedSlots.Add(slot.Id);
                                if (nextSlot != null) triedSlots.Add(nextSlot.Id);
                                evaluatedSlots++;

                                var matrixEntry = new DiagnosticMatrixEntry
                                {
                                    Day = (int)day,
                                    DayName = day.ToString(),
                                    TimeSlotId = slot.Id,
                                    TimeSlotName = slot.Name
                                };

                                var mainGroupKey = $"{group.Id}-{day}-{slot.Id}";
                                var mainGroupKey2 = nextSlot != null ? $"{group.Id}-{day}-{nextSlot.Id}" : null;
                                var subgroupKey = subgroup != null ? $"{group.Id}-Seq{subgroup.Sequence}-{day}-{slot.Id}" : null;
                                var subgroupKey2 = (subgroup != null && nextSlot != null) ? $"{group.Id}-Seq{subgroup.Sequence}-{day}-{nextSlot.Id}" : null;
                                
                                bool isGroupBusy = false;
                                if (subgroup != null)
                                {
                                    if (groupBusy.TryGetValue(mainGroupKey, out var cf)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add(cf); }
                                    if (subgroupBusy.TryGetValue(subgroupKey!, out var cf2)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add(cf2); }
                                    if (options.GloballyReservedGroupSlots.TryGetValue($"{group.Id}_{(int)day}_{slot.Id}", out var cf3)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved: {cf3}"); }
                                    if (options.GloballyReservedSubgroupSlots.TryGetValue($"{group.Id}_Seq{subgroup.Sequence}_{(int)day}_{slot.Id}", out var cf4)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved subgroup: {cf4}"); }
                                        
                                    if (nextSlot != null)
                                    {
                                        if (groupBusy.TryGetValue(mainGroupKey2!, out var cf5)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add(cf5); }
                                        if (subgroupBusy.TryGetValue(subgroupKey2!, out var cf6)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add(cf6); }
                                        if (options.GloballyReservedGroupSlots.TryGetValue($"{group.Id}_{(int)day}_{nextSlot.Id}", out var cf7)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved: {cf7}"); }
                                        if (options.GloballyReservedSubgroupSlots.TryGetValue($"{group.Id}_Seq{subgroup.Sequence}_{(int)day}_{nextSlot.Id}", out var cf8)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved subgroup: {cf8}"); }
                                    }
                                }
                                else
                                {
                                    if (groupBusy.TryGetValue(mainGroupKey, out var cf)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add(cf); }
                                    if (options.GloballyReservedGroupSlots.TryGetValue($"{group.Id}_{(int)day}_{slot.Id}", out var cf3)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved: {cf3}"); }
                                    
                                    if (nextSlot != null)
                                    {
                                        if (groupBusy.TryGetValue(mainGroupKey2!, out var cf5)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add(cf5); }
                                        if (options.GloballyReservedGroupSlots.TryGetValue($"{group.Id}_{(int)day}_{nextSlot.Id}", out var cf7)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved: {cf7}"); }
                                    }
                                    
                                    var allSubgroupsForGroup = options.LabSubgroups.Where(ls => ls.OriginalStudentGroupId == group.Id).ToList();
                                    foreach (var ls in allSubgroupsForGroup)
                                    {
                                        if (subgroupBusy.TryGetValue($"{group.Id}-Seq{ls.Sequence}-{day}-{slot.Id}", out var scf)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Subgroup busy: {scf}"); }
                                        if (options.GloballyReservedSubgroupSlots.TryGetValue($"{group.Id}_Seq{ls.Sequence}_{(int)day}_{slot.Id}", out var scf2)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved subgroup: {scf2}"); }
                                        
                                        if (nextSlot != null)
                                        {
                                            if (subgroupBusy.TryGetValue($"{group.Id}-Seq{ls.Sequence}-{day}-{nextSlot.Id}", out var scf3)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Subgroup busy: {scf3}"); }
                                            if (options.GloballyReservedSubgroupSlots.TryGetValue($"{group.Id}_Seq{ls.Sequence}_{(int)day}_{nextSlot.Id}", out var scf4)) { isGroupBusy = true; matrixEntry.BlockingSessions.Add($"Global reserved subgroup: {scf4}"); }
                                        }
                                    }
                                }

                                var groupDayCourseKey = $"{group.Id}-{day}-{course.Id}";
                                var subgroupDayCourseKey = subgroup != null ? $"{group.Id}-Seq{subgroup.Sequence}-{day}-{course.Id}" : null;
                                
                                bool isGroupCourseDayLimit = false;
                                if (subgroup != null)
                                {
                                    if (subgroupCourseDays.Contains(subgroupDayCourseKey!)) isGroupCourseDayLimit = true;
                                }
                                else
                                {
                                    if (groupCourseDays.Contains(groupDayCourseKey)) isGroupCourseDayLimit = true;
                                }

                                int dailySessionsBefore = subgroup != null
                                    ? (groupDayLoad.GetValueOrDefault($"{group.Id}-{day}") + subgroupDayLoad.GetValueOrDefault($"{group.Id}-Seq{subgroup.Sequence}-{day}"))
                                    : groupDayLoad.GetValueOrDefault($"{group.Id}-{day}");
                                int slotsToAdd = nextSlot != null ? 2 : 1;
                                bool exceedsMaxDailyHours = options.MaxHoursPerGroupPerDay > 0 &&
                                    ((dailySessionsBefore + slotsToAdd) * (duration / 60.0) > options.MaxHoursPerGroupPerDay);

                                bool isFeasible = true;

                                if (isGroupBusy) { 
                                    sawGroupBusy = true; 
                                    failedByGroup++; 
                                    matrixEntry.IsGroupFree = false;
                                    matrixEntry.FinalReason = subgroup != null ? "Lab subgroup busy" : "Main group busy";
                                    if (matrixEntry.BlockingSessions.Any()) matrixEntry.FinalReason += ". Blocked by: " + string.Join(", ", matrixEntry.BlockingSessions.Distinct());
                                    isFeasible = false;
                                }
                                else if (isGroupCourseDayLimit) { 
                                    sawGroupCourseDayLimit = true; 
                                    failedByGroup++; 
                                    matrixEntry.IsGroupFree = false;
                                    matrixEntry.FinalReason = "Group already has course today";
                                    isFeasible = false;
                                }
                                else if (exceedsMaxDailyHours) {
                                    failedByGroup++;
                                    matrixEntry.IsGroupFree = false;
                                    matrixEntry.FinalReason = $"Exceeds max daily hours ({options.MaxHoursPerGroupPerDay}h)";
                                    isFeasible = false;
                                }
                                else {
                                    matrixEntry.IsGroupFree = true;
                                    matrixEntry.IsSubgroupFree = true;
                                }

                                List<Instructor?> feasibleInstructors = new();
                                bool anyInstructorAvailableForSlot = false;
                                
                                if (isTbaMode)
                                {
                                    feasibleInstructors.Add(null);
                                    anyInstructorAvailableForSlot = true;
                                }
                                else if (candidateInstructors.Any())
                                {
                                    foreach (var inst in candidateInstructors)
                                    {
                                        bool isInstAvailable1 = !options.RespectInstructorAvailability ||
                                                               (!instructorsWithRecords.Any() && !options.RespectInstructorAvailability) || 
                                                               availability.Any(a => a.InstructorId == inst.Id && a.Day == day && a.TimeSlotId == slot.Id && a.IsAvailable);
                                        
                                        bool isInstAvailable2 = nextSlot == null || !options.RespectInstructorAvailability ||
                                                               (!instructorsWithRecords.Any() && !options.RespectInstructorAvailability) || 
                                                               availability.Any(a => a.InstructorId == inst.Id && a.Day == day && a.TimeSlotId == nextSlot.Id && a.IsAvailable);

                                        bool isInstAvailable = isInstAvailable1 && isInstAvailable2;
                                        if (isInstAvailable) sawInstructorAvailable = true;

                                        if (!isInstAvailable)
                                        {
                                            instructorDiagnostics[inst.Id].Add($"{day} {slot.Name}" + (nextSlot != null ? $" / {nextSlot.Name}" : "") + " - Not available (Availability rules)");
                                            continue;
                                        }

                                        if (instructorBusy.TryGetValue($"{inst.Id}-{day}-{slot.Id}", out var instConflict) || (nextSlot != null && instructorBusy.TryGetValue($"{inst.Id}-{day}-{nextSlot.Id}", out instConflict)))
                                        {
                                            instructorDiagnostics[inst.Id].Add($"{day} {slot.Name}" + (nextSlot != null ? $" / {nextSlot.Name}" : "") + $" - {instConflict}");
                                            matrixEntry.BlockingSessions.Add($"Instructor {inst.NameEn}: {instConflict}");
                                        }
                                        else if (options.GloballyReservedInstructorSlots.TryGetValue($"{inst.Id}_{(int)day}_{slot.Id}", out var globalRmConflict) || (nextSlot != null && options.GloballyReservedInstructorSlots.TryGetValue($"{inst.Id}_{(int)day}_{nextSlot.Id}", out globalRmConflict)))
                                        {
                                            instructorDiagnostics[inst.Id].Add($"{day} {slot.Name}" + (nextSlot != null ? $" / {nextSlot.Name}" : "") + $" - {globalRmConflict}");
                                            matrixEntry.BlockingSessions.Add($"Instructor {inst.NameEn} reserved: {globalRmConflict}");
                                        }
                                        else
                                        {
                                            feasibleInstructors.Add(inst);
                                            anyInstructorAvailableForSlot = true;
                                        }
                                    }

                                    if (candidateInstructors.Any(i => !options.RespectInstructorAvailability || availability.Any(a => a.InstructorId == i.Id && a.Day == day && a.TimeSlotId == slot.Id && a.IsAvailable)) && !anyInstructorAvailableForSlot)
                                    {
                                        sawInstructorBusy = true;
                                    }
                                }

                                matrixEntry.IsInstructorFree = anyInstructorAvailableForSlot;
                                matrixEntry.FreePracticalInstructorsCount = feasibleInstructors.Count(i => i != null);

                                if (!anyInstructorAvailableForSlot && candidateInstructors.Any())
                                {
                                    failedByInstructor++;
                                    if (isFeasible) 
                                    {
                                        matrixEntry.FinalReason = "Instructor busy or unavailable";
                                        var instBlocks = matrixEntry.BlockingSessions.Where(b => b.StartsWith("Instructor")).Distinct().ToList();
                                        if (instBlocks.Any()) matrixEntry.FinalReason += ". Blocked by: " + string.Join(", ", instBlocks);
                                    }
                                    isFeasible = false;
                                }

                                bool roomFailedThisSlot = false;
                                if (!sawRoomSuitable) { 
                                    failedByRoom++;
                                    roomFailedThisSlot = true;
                                    if (isFeasible) matrixEntry.FinalReason = "No globally suitable room";
                                    isFeasible = false;
                                } // Early exit if no rooms are suitable globally

                                var availableRooms = feasibleRoomsGlobal.Where(r => 
                                    !roomBusy.ContainsKey($"{r.Id}-{day}-{slot.Id}") &&
                                    !options.GloballyReservedRoomSlots.ContainsKey($"{r.Id}_{(int)day}_{slot.Id}") &&
                                    (nextSlot == null || (!roomBusy.ContainsKey($"{r.Id}-{day}-{nextSlot.Id}") && !options.GloballyReservedRoomSlots.ContainsKey($"{r.Id}_{(int)day}_{nextSlot.Id}")))
                                ).ToList();

                                matrixEntry.AvailableLabsCount = availableRooms.Count;
                                matrixEntry.IsLabAvailable = availableRooms.Count > 0;

                                if (feasibleRoomsGlobal.Any() && availableRooms.Count == 0)
                                {
                                    sawRoomBusy = true;
                                    foreach (var rm in feasibleRoomsGlobal)
                                    {
                                        if (roomBusy.TryGetValue($"{rm.Id}-{day}-{slot.Id}", out var rmConflict)) { roomConflicts.Add(rmConflict); matrixEntry.BlockingSessions.Add($"Room {rm.Code}: {rmConflict}"); }
                                        if (nextSlot != null && roomBusy.TryGetValue($"{rm.Id}-{day}-{nextSlot.Id}", out var rmConflict2)) { roomConflicts.Add(rmConflict2); matrixEntry.BlockingSessions.Add($"Room {rm.Code}: {rmConflict2}"); }
                                        
                                        if (options.GloballyReservedRoomSlots.TryGetValue($"{rm.Id}_{(int)day}_{slot.Id}", out var globalRmConflict)) { roomConflicts.Add(globalRmConflict); matrixEntry.BlockingSessions.Add($"Room {rm.Code} reserved: {globalRmConflict}"); }
                                        if (nextSlot != null && options.GloballyReservedRoomSlots.TryGetValue($"{rm.Id}_{(int)day}_{nextSlot.Id}", out var globalRmConflict2)) { roomConflicts.Add(globalRmConflict2); matrixEntry.BlockingSessions.Add($"Room {rm.Code} reserved: {globalRmConflict2}"); }
                                    }
                                    if (!roomFailedThisSlot)
                                    {
                                        failedByRoom++;
                                        roomFailedThisSlot = true;
                                    }
                                    
                                    // Notify instructors that they WERE available, but room blocked it
                                    foreach(var inst in feasibleInstructors)
                                    {
                                        if (inst != null)
                                            instructorDiagnostics[inst.Id].Add($"{day} {slot.Name}" + (nextSlot != null ? $" / {nextSlot.Name}" : "") + " - Available, but no free rooms");
                                    }
                                    
                                    if (isFeasible)
                                    {
                                        matrixEntry.FinalReason = isLab ? "No lab available (occupied)" : "No room available (occupied)";
                                        var roomBlocks = matrixEntry.BlockingSessions.Where(b => b.StartsWith("Room")).Distinct().ToList();
                                        if (roomBlocks.Any()) matrixEntry.FinalReason += ". Blocked by: " + string.Join(", ", roomBlocks.Take(3)) + (roomBlocks.Count > 3 ? "..." : "");
                                    }
                                    isFeasible = false;
                                }

                                if (availableRooms.Count == 0 && !roomFailedThisSlot) { 
                                    failedByRoom++; 
                                    if (isFeasible) matrixEntry.FinalReason = isLab ? "No lab available" : "No room available";
                                    isFeasible = false;
                                }
                                
                                if (isFeasible) matrixEntry.FinalReason = "Feasible candidate";
                                if (diagMatrix.Matrix.Count < 40) diagMatrix.Matrix.Add(matrixEntry);

                                if (!isFeasible) continue;

                                foreach (var instructor in feasibleInstructors)
                                {
                                    foreach (var room in availableRooms)
                                    {
                                        var mainLoadKey = $"{group.Id}-{day}";
                                        var subLoadKey = subgroup != null ? $"{group.Id}-Seq{subgroup.Sequence}-{day}" : null;
                                        
                                        int mainLoad = groupDayLoad.TryGetValue(mainLoadKey, out var ml) ? ml : 0;
                                        int subLoad = subLoadKey != null && subgroupDayLoad.TryGetValue(subLoadKey, out var sl) ? sl : 0;
                                        
                                        int currentDayLoad = 0;
                                        if (subgroup != null)
                                        {
                                            currentDayLoad = mainLoad + subLoad; // Subgroup cares about its own load + main group load
                                        }
                                        else
                                        {
                                            // Theory cares about main group load + ALL subgroups load on that day
                                            var allSubgroupsForGroup = options.LabSubgroups.Where(ls => ls.OriginalStudentGroupId == group.Id).ToList();
                                            int allSubLoad = allSubgroupsForGroup.Sum(ls => subgroupDayLoad.TryGetValue($"{group.Id}-Seq{ls.Sequence}-{day}", out var l) ? l : 0);
                                            currentDayLoad = mainLoad + allSubLoad;
                                        }
                                        
                                        int roomUsage = roomUsageCount.TryGetValue(room.Id, out int usage) ? usage : 0;
                                        int capacityDiff = Math.Max(0, room.Capacity - studentsCount);
                                        
                                        int instUsage = instructor != null && instructorUsageCount.TryGetValue(instructor.Id, out int iu) ? iu : 0;
                                        int instDayLd = instructor != null && instructorDayLoad.TryGetValue($"{instructor.Id}-{day}", out int idl) ? idl : 0;
                                        // IsPrimary is reserved for future Preferred Instructor feature. Currently not used in scheduling.

                                        int score = 0;
                                        
                                        // 1. Balance Days (Fewer sessions on this day = higher score)
                                        score -= currentDayLoad * 100;
                                        
                                        // 2. Bonus for unused day
                                        if (currentDayLoad == 0) score += 500;
                                        
                                        // 3. Prefer morning slots
                                        if (options.PreferMorningSlots) score -= slot.OrderIndex * 10;
                                        
                                        // 4. Room tie-breaker
                                        int totalSlotsPerRoom = days.Count * activeTimeSlots.Count;
                                        double roomUtilization = totalSlotsPerRoom > 0 ? ((double)roomUsage / totalSlotsPerRoom) * 100.0 : 0;
                                        
                                        int roomDayUsage = activeTimeSlots.Count(s => roomBusy.ContainsKey($"{room.Id}-{day}-{s.Id}") || options.GloballyReservedRoomSlots.ContainsKey($"{room.Id}_{(int)day}_{s.Id}"));
                                        
                                        // Room Load Balancing
                                        if (roomUsage == 0) score += 300;
                                        else if (roomUtilization < 30) score += 100;
                                        
                                        score -= roomUsage * 25;
                                        score -= roomDayUsage * 20;
                                        
                                        if (roomUtilization >= 80 && roomUtilization < 100) score -= 500;
                                        if (roomUtilization >= 100) score -= 2000;

                                        if (!RoomTypeHelper.IsCompatibleRoomType(requiredType, room.Type)) score -= 50; // Penalty if type mismatched
                                        score -= Math.Min(capacityDiff, 30); // Prefer tighter fit, but capped so it doesn't override load balancing
                                        
                                        // 5. Instructor scoring
                                        score -= instDayLd * 50; // Penalize heavy day load for instructor
                                        score -= instUsage * 5; // Penalize high overall usage for instructor

                                        // 6. Protect consecutive pairs if group has pending 3-hour theory
                                        if (groupHasPending3HourTheory && !isConsecutiveBlock)
                                        {
                                            int pairsBefore = 0;
                                            int pairsAfter = 0;
                                            
                                            var activeSlots = activeTimeSlots.OrderBy(s => s.OrderIndex).ToList();
                                            for (int k = 0; k < activeSlots.Count - 1; k++)
                                            {
                                                var s1 = activeSlots[k];
                                                var s2 = activeSlots[k+1];
                                                
                                                bool s1Free = !groupBusy.ContainsKey($"{group.Id}-{day}-{s1.Id}");
                                                bool s2Free = !groupBusy.ContainsKey($"{group.Id}-{day}-{s2.Id}");
                                                
                                                if (s1Free && s2Free) pairsBefore++;
                                                
                                                if (s1.Id == slot.Id) s1Free = false;
                                                if (s2.Id == slot.Id) s2Free = false;
                                                
                                                if (s1Free && s2Free) pairsAfter++;
                                            }
                                            
                                            if (pairsBefore > 0 && pairsAfter == 0)
                                            {
                                                score -= 5000; // Massive penalty for destroying the LAST pair on this day!
                                            }
                                            else if (pairsBefore > pairsAfter)
                                            {
                                                score -= 1000; // Moderate penalty for reducing pairs
                                            }
                                        }

                                        if (isOwned && ownedWindow != null && room.Id == ownedWindow.PreferredRoomId)
                                        {
                                            score += 2000;
                                        }

                                        bool intersectsWindow = false;
                                        if (pass == 1)
                                        {
                                            var candidateSlots = nextSlot != null ? new[] { slot.Id, nextSlot.Id } : new[] { slot.Id };
                                            foreach (var cSlotId in candidateSlots)
                                            {
                                                if (protectedGroupSlots.Contains($"{group.Id}-{day}-{cSlotId}") ||
                                                    (instructor != null && protectedInstructorSlots.Contains($"{instructor.Id}-{day}-{cSlotId}")) ||
                                                    protectedRoomSlots.Contains($"{room.Id}-{day}-{cSlotId}"))
                                                {
                                                    intersectsWindow = true;
                                                    break;
                                                }
                                            }
                                        }

                                        candidates.Add(new ScheduleCandidate
                                        {
                                            Day = day,
                                            Slot = slot,
                                            Slot2 = nextSlot,
                                            Room = room,
                                            Instructor = instructor,
                                            Score = score,
                                            DayLoad = currentDayLoad,
                                            RoomUsage = roomUsage,
                                            CapacityDiff = capacityDiff,
                                            IntersectsProtectedWindow = intersectsWindow,
                                            IsOwned = isOwned,
                                            OccupiedSlotIds = nextSlot != null ? new List<int> { slot.Id, nextSlot.Id } : new List<int> { slot.Id }
                                        });
                                    } // close inst loop
                                } // close room loop
                        
                        // Atomically evaluated exact pair - if valid, schedule immediately
                        if (isOwned && candidates.Any())
                        {
                            break; // Stop evaluating other combinations
                        }
                    } // close combo
                    
                    if (candidates.Any())
                        {
                            ScheduleCandidate? bestCandidate = null;
                            if (pass == 1)
                            {
                                // Stage A: Try to find a candidate that does not intersect any protected window
                                var safeCandidates = candidates.Where(c => !c.IntersectsProtectedWindow).ToList();
                                if (safeCandidates.Any())
                                {
                                    bestCandidate = safeCandidates.OrderByDescending(c => c.Score).ThenBy(c => c.Room.Code).First();
                                }
                                else
                                {
                                    // Stage B: Fallback
                                    bestCandidate = candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Room.Code).First();
                                }
                            }
                            else
                            {
                                bestCandidate = candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Room.Code).First();
                            }
                            
                            var day = bestCandidate.Day;
                            var slot = bestCandidate.Slot;
                            var slot2 = bestCandidate.Slot2;
                            var room = bestCandidate.Room;
                            var instructor = bestCandidate.Instructor;

                            string logicalSessionKey = currentDemand.LogicalSessionKey;
                            var commitResult = CommitCandidate(bestCandidate, logicalSessionKey, course, group, subgroup, isLab, duration, options.TimetableId, o.PlanItemId, groupBusy, subgroupBusy, instructorBusy, roomBusy, groupDayLoad, subgroupDayLoad, instructorDayLoad, roomUsageCount, instructorUsageCount, groupCourseDays, subgroupCourseDays, scheduled);

                            if (commitResult.Success)
                            {
                                // Guard ViolatedByPractical: only set AFTER entries are committed
                                if (pass == 1 && bestCandidate.IntersectsProtectedWindow)
                                {
                                    MarkIntersectedWindowsAsViolated(allProtectedWindows, bestCandidate, group, course);
                                }
                                
                                if (pass == 2 && isConsecutiveBlock && slot2 != null && ownedWindow != null)
                                {
                                    if (bestCandidate.IsOwned)
                                    {
                                        ownedWindow.Status = "UsedByOwner";
                                    }
                                    else
                                    {
                                        ownedWindow.Status = "Released";
                                        ownedWindow.ViolationDetails = "Scheduled in an alternative valid block.";
                                    }
                                }

                                placed = true;
                            }
                        }
                        if (!placed)
                        {
                            if (pass == 2 && isConsecutiveBlock)
                            {
                                var failedWindow = allProtectedWindows.FirstOrDefault(w => w.Status == "Reserved" && w.CourseId == course.Id && w.GroupId == group.Id);
                                if (failedWindow != null)
                                {
                                    failedWindow.Status = "Unavailable";
                                    failedWindow.ViolationDetails = "Window was invalid during atomic evaluation.";
                                }
                            }

                            result.Unscheduled++;
                            var componentName = isLab ? "Practical" : "Theory";
                            
                            string reasonCode = "Unknown";
                            string reasonTitle = "Unknown";
                            string diagReason = "";
                            string extraInstructorDetails = "";
                            
                            if (candidateInstructors.Any())
                            {
                                extraInstructorDetails = $"\nCandidate {componentName} Instructors checked:\n";
                                foreach (var inst in candidateInstructors)
                                {
                                    var diags = instructorDiagnostics[inst.Id];
                                    extraInstructorDetails += $"- {inst.NameEn}:\n";
                                    
                                    string diagSummaryForInst = "";
                                    
                                    if (!diags.Any())
                                    {
                                        diagSummaryForInst = $"{inst.NameEn}: Available but never selected due to room/group conflicts.";
                                        extraInstructorDetails += "  Status: Available but never selected due to room/group conflicts.\n";
                                    }
                                    else if (diags.Count == evaluatedSlots)
                                    {
                                        diagSummaryForInst = $"{inst.NameEn}: Busy / Rejected in ALL {evaluatedSlots} evaluated slots.";
                                        extraInstructorDetails += "  Status: Busy / Rejected in ALL evaluated slots.\n";
                                        extraInstructorDetails += "  Blocking sessions:\n  * " + string.Join("\n  * ", diags.Take(5));
                                        if (diags.Count > 5) extraInstructorDetails += $"\n  * ...and {diags.Count - 5} more";
                                        extraInstructorDetails += "\n";
                                    }
                                    else
                                    {
                                        diagSummaryForInst = $"{inst.NameEn}: Busy in {diags.Count} out of {evaluatedSlots} evaluated slots.";
                                        extraInstructorDetails += $"  Status: Busy in {diags.Count} out of {evaluatedSlots} evaluated slots.\n";
                                        extraInstructorDetails += "  Blocking sessions:\n  * " + string.Join("\n  * ", diags.Take(5));
                                        if (diags.Count > 5) extraInstructorDetails += $"\n  * ...and {diags.Count - 5} more";
                                        extraInstructorDetails += "\n";
                                    }
                                    diagMatrix.Summary.PracticalInstructorsChecked.Add(diagSummaryForInst);
                                }
                            }
                            
                            if (!sawInstructorCandidate) 
                            {
                                reasonCode = isLab ? "MissingPracticalInstructorAssignment" : "MissingTheoryInstructorAssignment";
                                reasonTitle = $"No {componentName} Instructor Assigned";
                                diagReason = $"No {componentName.ToLower()} instructor assigned to the course.";
                            }
                            else if (sawInstructorHasNoRecords && options.RespectInstructorAvailability) 
                            {
                                reasonCode = "InstructorHasNoAvailabilityRecords";
                                reasonTitle = $"{componentName} Instructor Availability Not Provided";
                                diagReason = $"{componentName} Instructor(s) have no availability records and availability is strictly enforced.";
                            }
                            else if (!sawInstructorAvailable) 
                            {
                                reasonCode = "InstructorNotAvailable";
                                reasonTitle = $"{componentName} Instructor Not Available";
                                diagReason = $"The assigned {componentName.ToLower()} instructor(s) are explicitly unavailable during these times.";
                            }
                            else
                            {
                                var reason = ResolveFailureReason(course, options, instructors, availability, days.Count, activeTimeSlots.Count, sawInstructorCandidate, sawInstructorHasNoRecords,
                                    sawInstructorAvailable, sawInstructorBusy, sawRoomTypeMatch, sawRoomCapacityMatch, sawRoomFeatureMismatch, sawRoomSuitable,
                                    sawRoomBusy, sawGroupBusy, sawGroupCourseDayLimit, instructorConflicts, roomConflicts, triedInstructors, componentName, out string additionalInstructorDetails);
                                reasonCode = reason.Code;
                                reasonTitle = reason.Title;
                                
                                if (isConsecutiveBlock)
                                {
                                    reasonCode = "NoConsecutiveTheoryBlockAvailable";
                                    reasonTitle = "No Consecutive Theory Block";
                                    diagReason = "No consecutive theory block available for 3-hour theory course.";
                                }
                                // Override generic reasons if we have specific stats
                                else if (failedByInstructor == evaluatedSlots && evaluatedSlots > 0)
                                {
                                    reasonCode = isLab ? "AllPracticalInstructorsBusy" : "AllTheoryInstructorsBusy";
                                    reasonTitle = $"All {componentName} Instructors Busy";
                                    diagReason = $"All {componentName.ToLower()} instructors assigned to {course.Code} were busy across all valid candidate slots.";
                                }
                            }
                            
                            var sessionType = isLab ? "Practical" : "Theory";
                            
                            string finalReasonDetails;
                            if (isLab || isConsecutiveBlock)
                            {
                                diagMatrix.Summary.EvaluatedSlots = evaluatedSlots;
                                diagMatrix.Summary.RejectedByGroup = failedByGroup;
                                diagMatrix.Summary.RejectedByInstructor = failedByInstructor;
                                diagMatrix.Summary.RejectedByRoom = failedByRoom;
                                
                                if (failedByGroup >= failedByInstructor && failedByGroup >= failedByRoom && failedByGroup > 0)
                                    diagMatrix.MainReason = isConsecutiveBlock ? "Student group is busy in most consecutive slot pairs." : "Student group/subgroup has no free matching slots.";
                                else if (failedByInstructor >= failedByGroup && failedByInstructor >= failedByRoom && failedByInstructor > 0)
                                    diagMatrix.MainReason = isConsecutiveBlock ? "Instructor is not available for consecutive slot pairs." : "Practical instructor is busy in most matching slots.";
                                else if (failedByRoom >= failedByGroup && failedByRoom >= failedByInstructor && failedByRoom > 0)
                                    diagMatrix.MainReason = isConsecutiveBlock ? "No same compatible room was available for both consecutive slots." : "Matching labs are not available in the remaining free slots.";
                                else
                                    diagMatrix.MainReason = isConsecutiveBlock ? "No common consecutive intersection between group, instructor, and room." : "No common free intersection between group, practical instructor, and lab.";
                                    
                                if (isConsecutiveBlock)
                                {
                                    if (diagMatrix.MainReason.Contains("group is busy"))
                                    {
                                        diagMatrix.Suggestions.SuggestedGroups.Add("Move one blocking group session to free a consecutive pair.");
                                        diagMatrix.Suggestions.SuggestedGroups.Add("Regenerate with 3-hour theory priority enabled.");
                                        diagMatrix.Suggestions.SuggestedGroups.Add("Increase allowed days/time slots.");
                                    }
                                    else if (diagMatrix.MainReason.Contains("room was available"))
                                    {
                                        diagMatrix.Suggestions.SuggestedRooms.Add("Add compatible LectureHall/Auditorium availability.");
                                    }
                                    else if (diagMatrix.MainReason.Contains("Instructor is not available"))
                                    {
                                        diagMatrix.Suggestions.SuggestedInstructors.Add("Assign another theory instructor if instructor is bottleneck.");
                                        diagMatrix.Suggestions.SuggestedInstructors.Add("Manually rebalance schedule for instructor.");
                                    }
                                }
                                else
                                {
                                    if (candidateInstructors.Count == 1 && evaluatedSlots > 0)
                                    {
                                        diagMatrix.Suggestions.SuggestedInstructors.Add("Only one practical instructor is assigned. Add another practical instructor to increase scheduling flexibility.");
                                    }
                                    else if (candidateInstructors.Count == 0)
                                    {
                                        diagMatrix.Suggestions.SuggestedInstructors.Add("No practical instructor assigned.");
                                    }
                                    else if (candidateInstructors.Count > 1)
                                    {
                                        diagMatrix.Suggestions.SuggestedInstructors.Add("Multiple practical instructors were evaluated.");
                                    }

                                    var partialRoomOpts = diagMatrix.Matrix.Where(m => m.IsGroupFree && m.IsInstructorFree && !m.IsLabAvailable).ToList();
                                    if (partialRoomOpts.Any())
                                    {
                                        foreach (var opt in partialRoomOpts.Take(2))
                                            diagMatrix.Suggestions.SuggestedLabSlots.Add($"{opt.DayName} {opt.TimeSlotName} - Group & Instructor Free, Labs Busy. Suggestion: free a lab or move another lab session.");
                                    }
                                    var partialInstOpts = diagMatrix.Matrix.Where(m => m.IsGroupFree && m.IsLabAvailable && !m.IsInstructorFree).ToList();
                                    if (partialInstOpts.Any())
                                    {
                                        foreach (var opt in partialInstOpts.Take(2))
                                            diagMatrix.Suggestions.SuggestedLabSlots.Add($"{opt.DayName} {opt.TimeSlotName} - Group Free, Labs ({opt.AvailableLabsCount}) Available, Instructor Busy. Suggestion: add another practical instructor or move instructor conflict.");
                                    }
                                }
                                
                                if (reasonTitle == "Candidate failure" && !string.IsNullOrWhiteSpace(diagMatrix.MainReason))
                                {
                                    reasonTitle = diagMatrix.MainReason;
                                }
                                else if (isConsecutiveBlock && !string.IsNullOrWhiteSpace(diagMatrix.MainReason))
                                {
                                    reasonTitle = diagMatrix.MainReason;
                                    diagReason = diagMatrix.MainReason;
                                }

                                if (isConsecutiveBlock)
                                {
                                    var groupWindows = allProtectedWindows.Where(w => w.GroupId == group.Id).ToList();
                                    diagMatrix.ConsecutiveBlockSummaries.Add(new GroupConsecutiveBlockSummary
                                    {
                                        GroupId = group.Id,
                                        GroupName = group.Name,
                                        RequiredBlocks = groupWindows.Count,
                                        ProtectedWindowsCreated = groupWindows.Count,
                                        ProtectedWindowsPreserved = groupWindows.Count(w => w.Status == "Reserved" || w.Status == "UsedByOwner"),
                                        UsedByOwner = groupWindows.Count(w => w.Status == "UsedByOwner"),
                                        ViolatedByPractical = groupWindows.Count(w => w.Status == "ViolatedByPractical"),
                                        Released = groupWindows.Count(w => w.Status == "Released"),
                                        Unavailable = groupWindows.Count(w => w.Status == "Unavailable"),
                                        SuccessfullyScheduled = scheduled
                                            .Where(s => s.GroupId == group.Id && !s.IsPractical)
                                            .GroupBy(s => !string.IsNullOrEmpty(s.LogicalSessionKey) ? s.LogicalSessionKey : $"single:{s.Id}:{s.Day}:{s.TimeSlotId}")
                                            .Count(g => g.Count() >= 2 || g.Sum(x => x.DurationMinutes) >= 150),
                                        RemainingUnscheduled = result.UnscheduledSessions.Count(u => u.StudentGroupId == group.Id && u.FailureReasonCode == "NoConsecutiveTheoryBlockAvailable") + 1
                                    });

                                    foreach (var w in groupWindows)
                                    {
                                        diagMatrix.ProtectedWindows.Add(new ProtectedWindowDiagnostic
                                        {
                                            OwnerSessionKey = w.OwnerSessionKey,
                                            CourseCode = w.CourseCode,
                                            GroupName = w.GroupName,
                                            InstructorName = w.InstructorName,
                                            Day = (int)w.Day,
                                            DayName = w.Day.ToString(),
                                            FirstSlotId = w.FirstSlotId,
                                            FirstSlotName = activeTimeSlots.FirstOrDefault(s => s.Id == w.FirstSlotId)?.Name ?? "",
                                            SecondSlotId = w.SecondSlotId,
                                            SecondSlotName = activeTimeSlots.FirstOrDefault(s => s.Id == w.SecondSlotId)?.Name ?? "",
                                            PreferredRoomId = w.PreferredRoomId,
                                            PreferredRoomName = rooms.FirstOrDefault(r => r.Id == w.PreferredRoomId)?.Name ?? "",
                                            Status = w.Status,
                                            ViolationDetails = w.ViolationDetails
                                        });
                                    }

                                    GenerateRebalancingSuggestions(diagMatrix, course, group, duration, days, activeTimeSlots, scheduled, options, offerings, groups, candidateInstructors, activeRooms, allProtectedWindows, availability);
                                }

                                finalReasonDetails = JsonSerializer.Serialize(diagMatrix, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
                            }
                            else
                            {
                                var detail = $"Required type: {requiredRoomTypeStr}. " +
                                             $"Active rooms checked: {activeRooms.Count}. " +
                                             $"Matching type rooms: {activeTypeRoomsCount}. " +
                                             $"Capacity matching rooms: {activeCapacityRoomsCount}. ";
                                
                                if (options.RespectRoomFeatures)
                                    detail += $"Feature matching rooms: {activeFeatureRoomsCount}. \n";
                                else
                                    detail += $"Room features were ignored because they are informational only. \n";
                                
                                detail += $"\nAllowed days: {days.Count}\n" +
                                          $"Allowed slots: {days.Count * activeTimeSlots.Count}\n" +
                                          $"Candidate slots evaluated: {evaluatedSlots}\n" +
                                          $"Rejected by group/subgroup busy: {failedByGroup}\n" +
                                          $"Rejected by instructor busy: {failedByInstructor}\n" +
                                          $"Rejected by room: {failedByRoom}\n" +
                                          $"Selected: none\n";
                                
                                detail += extraInstructorDetails;
                                
                                int scheduledCount = scheduled.Count(s => s.GroupId == group.Id);
                                int requiredCount = groupRequiredSessions.ContainsKey(group.Id) ? groupRequiredSessions[group.Id] : 0;
                                var extraDetails = BuildFailureDetails(course, group, sessionType, reasonCode, requiredCount, scheduledCount, groupAvailableSlots);
                                finalReasonDetails = detail + diagReason + "\n" + extraDetails;
                            }
                                         
                            result.Diagnostics.Add($"{reasonTitle}: {course.Code} for {group.Code} ({sessionType.ToLowerInvariant()} session {currentDemand.SessionOrdinal}/{count})");
                            
                            AddUnscheduled(result, course, group, subgroup, sessionType, currentDemand.SessionOrdinal, requiredRoomTypeStr,
                                reasonCode, reasonTitle, finalReasonDetails, triedDays.Count, triedSlots.Count,
                                triedRooms.Count, triedInstructors.Count, null);
                        }
                    }
                }

                if (pass == 1)
                {
                    if (labSessions > 0) 
                    {
                        var groupLabSubgroups = options.LabSubgroups.Where(ls => ls.CourseId == course.Id && ls.OriginalStudentGroupId == group.Id).ToList();
                        if (groupLabSubgroups.Any())
                        {
                            foreach (var sub in groupLabSubgroups)
                            {
                                int remainingSubLab = Math.Max(0, labSessions - groupExistingEntries.Count(e => e.IsPractical && e.TimetableLabSubgroupId == sub.Id));
                                if (remainingSubLab > 0)
                                    ScheduleSessions(remainingSubLab, true, sub);
                            }
                        }
                        else if (remainingLab > 0)
                        {
                            ScheduleSessions(remainingLab, true);
                        }
                    }
                }
                else if (pass == 2)
                {
                    if (remainingTheory > 0 && isConsecutiveTheory) ScheduleSessions(remainingTheory, false);
                }
                else if (pass == 3)
                {
                    if (remainingTheory > 0 && !isConsecutiveTheory) ScheduleSessions(remainingTheory, false);
                }
            }
        }
    }

        result.Entries = scheduled;
        result.Conflicts = scheduled.Count(e => e.HasConflict);
        return result;
    }

    private static string GetRequiredRoomType(CourseOffering o, bool isLab)
    {
        var type = isLab
            ? o.PracticalRoomType ?? RoomType.Lab
            : o.TheoryRoomType ?? o.Course.RequiredRoomType ?? RoomType.LectureHall;
        if (isLab && (type == RoomType.LectureHall || type == RoomType.Auditorium)) type = RoomType.Lab;
        return RoomTypeHelper.GetNormalizedName(type);
    }

    private static (string Code, string Title) ResolveFailureReason(
        Course course,
        GenerationOptions options,
        IReadOnlyList<Instructor> instructors,
        IReadOnlyList<InstructorAvailability> availability,
        int allowedDaysCount,
        int allowedTimeSlotsCount,
        bool sawInstructorCandidate,
        bool sawInstructorHasNoRecords,
        bool sawInstructorAvailable,
        bool sawInstructorBusy,
        bool sawRoomTypeMatch,
        bool sawRoomCapacityMatch,
        bool sawRoomFeatureMismatch,
        bool sawRoomSuitable,
        bool sawRoomBusy,
        bool sawGroupBusy,
        bool sawGroupCourseDayLimit,
        HashSet<string> instructorConflicts,
        HashSet<string> roomConflicts,
        HashSet<int> triedInstructors,
        string componentName,
        out string additionalInstructorDetails)
    {
        additionalInstructorDetails = "";
        
        if (allowedDaysCount == 0) return ("NoAllowedDays", "No allowed days");
        if (allowedTimeSlotsCount == 0) return ("NoAllowedTimeSlots", "No allowed time slots");

        // Advanced Instructor Diagnostics (Phase 2B Hotfix)
        if (!sawInstructorCandidate || (sawInstructorHasNoRecords && !sawInstructorAvailable) || !sawInstructorAvailable || sawInstructorBusy)
        {
            if (triedInstructors.Any())
            {
                string diagDetails = $"Course {course.Code} ({componentName}) failed instructor selection.\nCandidates checked: {triedInstructors.Count}\n";
                foreach (var instId in triedInstructors)
                {
                    var inst = instructors.FirstOrDefault(i => i.Id == instId);
                    if (inst == null) diagDetails += $"- ID {instId}: Missing\n";
                    else if (!inst.IsActive) diagDetails += $"- {inst.NameEn} (ID {instId}): Inactive\n";
                    else if (options.RespectInstructorAvailability && !availability.Any(a => a.InstructorId == inst.Id)) diagDetails += $"- {inst.NameEn}: No Availability Records\n";
                    else diagDetails += $"- {inst.NameEn}: Evaluated\n";
                }

                if (sawInstructorBusy && !sawRoomBusy)
                {
                    var confs = instructorConflicts.Take(5).ToList();
                    var confStr = confs.Any() ? "\nSpecific Slot Conflicts:\n" + string.Join("\n", confs) : "";
                    if (instructorConflicts.Count > 5) confStr += $"\n...and {instructorConflicts.Count - 5} more";
                    diagDetails += $"\nFinal reason: Candidates were busy in matching slots{confStr}";
                    additionalInstructorDetails = diagDetails;
                    return ("InstructorAlreadyBusy", "All candidate instructors were busy in valid slots.");
                }

                if (!sawInstructorAvailable)
                {
                    diagDetails += $"\nFinal reason: InstructorUnavailable (not available in matching slots)";
                    additionalInstructorDetails = diagDetails;
                    return ("InstructorUnavailable", "Instructor unavailable");
                }

                additionalInstructorDetails = diagDetails + "\nFinal reason: Unknown Candidate Failure";
                return ("CandidateFailure", "Candidate failure");
            }
            else
            {
                if (options.AllowUnassignedInstructor)
                {
                    additionalInstructorDetails = $"AllowUnassignedInstructor: true\nExpected behavior: should schedule as TBA. Final reason: TBA failed (likely room issue, but fallback triggered).";
                }
                else
                {
                    additionalInstructorDetails = $"Course {course.Code} failed instructor selection.\nCandidates: 0\nAllowUnassignedInstructor: false\nFinal reason: NoCandidatesAndTbaDisabled";
                    return ("NoCandidatesAndTbaDisabled", "No instructor candidates available and TBA disabled");
                }
            }
        }
        
        if (!sawInstructorCandidate) return ("NoAvailableInstructor", "No available instructor");
        if (sawInstructorHasNoRecords && !sawInstructorAvailable) return ("InstructorHasNoAvailabilityRecords", "Instructor has no availability records");
        if (!sawInstructorAvailable) return ("InstructorUnavailable", "Instructor unavailable");
        
        if (!sawRoomTypeMatch) return ("RoomTypeMismatch", "Room type mismatch");
        if (!sawRoomCapacityMatch) return ("RoomCapacityTooSmall", "Room capacity too small");
        if (sawRoomFeatureMismatch && !sawRoomSuitable) return ("RoomFeatureMismatch", "Room feature mismatch");
        
        if (!sawRoomSuitable) return ("NoSuitableRoom", "No suitable room");
        
        if (sawGroupCourseDayLimit) return ("SameCourseSameDayLimit", "Course already scheduled on all available days");
        if (sawGroupBusy && !sawRoomBusy && !sawInstructorBusy) return ("GroupAlreadyBusy", "Group already busy");
        if (sawInstructorBusy && !sawRoomBusy)
        {
            var confs = instructorConflicts.Take(5).ToList();
            var confStr = confs.Any() ? "\nCandidate Instructors checked:\n" + string.Join("\n", confs) : "";
            if (instructorConflicts.Count > 5) confStr += $"\n...and {instructorConflicts.Count - 5} more";
            additionalInstructorDetails += confStr;
            return ("InstructorAlreadyBusy", "All candidate instructors were busy in valid slots.");
        }
        if (sawRoomBusy)
        {
            var confs = roomConflicts.Take(5).ToList();
            var confStr = confs.Any() ? "\nConflicting Sessions:\n- " + string.Join("\n- ", confs) : "";
            if (roomConflicts.Count > 5) confStr += $"\n- ...and {roomConflicts.Count - 5} more";
            additionalInstructorDetails += confStr;
            return ("RoomAlreadyBusy", "Room already busy");
        }
        
        return ("NoValidCombinationFound", "No valid combination found");
    }

    private static string BuildFailureDetails(Course course, Group? group, string sessionType, string reasonCode, int groupRequiredSessions = 0, int groupScheduledSessions = 0, int groupAvailableSlots = 0)
    {
        var groupText = group == null ? "without a linked group" : $"for group {group.Code}";
        return reasonCode switch
        {
            "NoAllowedDays" => "No study days were available in the timetable settings.",
            "NoAllowedTimeSlots" => "No active or allowed time slots were available in the timetable settings.",
            "NoLinkedGroups" => $"Course {course.Code} is not linked to an eligible student group.",
            "NoAvailableInstructor" => $"No eligible instructor was found for course {course.Code}.",
            "InstructorHasNoAvailabilityRecords" => $"Assigned instructors for {course.Code} do not have availability records entered.",
            "InstructorUnavailable" => $"Instructors for {course.Code} have availability but are not available in the required slots.",
            "InstructorAlreadyBusy" => $"Instructors are available, but are already busy with other sessions.",
            "AssignedInstructorMissing" => $"The instructor formally assigned to {course.Code} could not be found in the system.",
            "AssignedInstructorInactive" => $"The instructor formally assigned to {course.Code} is marked as inactive.",
            "NoOfficialInstructorAndTbaDisabled" => $"Course {course.Code} has no formal instructor assigned, and TBA scheduling is disabled.",
            "RoomTypeMismatch" => $"No active room matched the required room type for this {sessionType.ToLowerInvariant()} session.",
            "RoomCapacityTooSmall" => $"No matching room had enough capacity for {group?.StudentsCount ?? 0} students.",
            "RoomFeatureMismatch" => $"Rooms exist but lack required features (Projector/Computers).",
            "RoomAlreadyBusy" => "Suitable rooms exist, but they were occupied in all tried combinations (Room slot already reserved by this or another timetable in the same semester).",
            "GroupAlreadyBusy" => groupAvailableSlots > 0 && group != null
                ? $"Group {group.Code} is fully booked.\nAvailable weekly slots: {groupAvailableSlots}\nAlready scheduled sessions: {groupScheduledSessions}\nRequired sessions: {groupRequiredSessions}\nRemaining unscheduled for group: {groupRequiredSessions - groupScheduledSessions}"
                : $"The student group was already busy in all tried combinations.",
            "SameCourseSameDayLimit" => $"The group already has this course scheduled on the available days. (Avoid Same Course Same Day).",
            "NoSuitableRoom" => $"No room satisfied the constraints.",
            _ => $"The scheduler tried all combinations, but none were valid."
        };
    }

    private static void AddUnscheduled(
        GenerationResult result,
        Course course,
        Group? group,
        TimetableLabSubgroup? labSubgroup,
        string sessionType,
        int sessionIndex,
        string requiredRoomType,
        string reasonCode,
        string reasonTitle,
        string reasonDetails,
        int triedDaysCount,
        int triedTimeSlotsCount,
        int triedRoomsCount,
        int triedInstructorsCount,
        Instructor? instructor)
    {
        result.Unscheduled++;
        result.UnscheduledSessions.Add(new UnscheduledSessionResultDto
        {
            CourseId = course.Id,
            CourseCode = course.Code,
            CourseName = course.NameEn,
            StudentGroupId = group?.Id,
            StudentGroupCode = group?.Code,
            StudentGroupName = group?.Name,
            TimetableLabSubgroupId = labSubgroup?.Id,
            TimetableLabSubgroupName = labSubgroup?.Name,
            InstructorId = instructor?.Id ?? course.AssignedInstructorId,
            InstructorName = instructor?.NameEn ?? course.AssignedInstructor?.NameEn,
            SessionType = sessionType,
            SessionIndex = sessionIndex,
            RequiredRoomType = requiredRoomType,
            FailureReasonCode = reasonCode,
            FailureReasonTitle = reasonTitle,
            FailureReasonDetails = reasonDetails,
            TriedDaysCount = triedDaysCount,
            TriedTimeSlotsCount = triedTimeSlotsCount,
            TriedRoomsCount = triedRoomsCount,
            TriedInstructorsCount = triedInstructorsCount
        });
        result.Unscheduled = result.UnscheduledSessions.Count;
    }

    private class ScheduleCandidate
    {
        public DayOfWeekEnum Day { get; set; }
        public TimeSlot Slot { get; set; } = null!;
        public TimeSlot? Slot2 { get; set; }
        public Room Room { get; set; } = null!;
        public Instructor? Instructor { get; set; }
        public int GroupId { get; set; }
        public int Score { get; set; }
        public int DayLoad { get; set; }
        public int RoomUsage { get; set; }
        public int CapacityDiff { get; set; }
        public bool IntersectsProtectedWindow { get; set; }
        public bool IsOwned { get; set; }
        public List<int> OccupiedSlotIds { get; set; } = new();
    }

    private CandidateCommitResult CommitCandidate(
        ScheduleCandidate candidate, 
        string logicalSessionKey, 
        Course course, 
        Group group, 
        TimetableLabSubgroup? subgroup,
        bool isLab,
        int duration,
        int timetableId,
        int? planItemId,
        Dictionary<string, string> groupBusy,
        Dictionary<string, string> subgroupBusy,
        Dictionary<string, string> instructorBusy,
        Dictionary<string, string> roomBusy,
        Dictionary<string, int> groupDayLoad,
        Dictionary<string, int> subgroupDayLoad,
        Dictionary<string, int> instructorDayLoad,
        Dictionary<int, int> roomUsageCount,
        Dictionary<int, int> instructorUsageCount,
        HashSet<string> groupCourseDays,
        HashSet<string> subgroupCourseDays,
        List<ScheduleEntry> scheduled)
    {
        var entries = new List<ScheduleEntry>();
        var slotsToCommit = new List<TimeSlot> { candidate.Slot };
        if (candidate.Slot2 != null) slotsToCommit.Add(candidate.Slot2);

        foreach (var slot in slotsToCommit)
        {
            var entry = new ScheduleEntry
            {
                TimetableId = timetableId,
                CourseId = course.Id,
                GroupId = group.Id,
                TimetableLabSubgroupId = subgroup?.Id,
                InstructorId = candidate.Instructor?.Id,
                RoomId = candidate.Room.Id,
                TimeSlotId = slot.Id,
                Day = candidate.Day,
                DurationMinutes = duration,
                HasConflict = false,
                IsPractical = isLab,
                ProgramCoursePlanItemId = planItemId,
                LogicalSessionKey = logicalSessionKey
            };
            entries.Add(entry);
        }

        // Apply busy sets
        foreach (var entry in entries)
        {
            string conflictStr = $"Current Timetable: {course.Code} {course.NameEn} - {entry.Day} {entry.TimeSlotId}";
            if (entry.RoomId > 0) 
            {
                roomBusy[$"{entry.RoomId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                if (!roomUsageCount.ContainsKey(entry.RoomId)) roomUsageCount[entry.RoomId] = 0;
                roomUsageCount[entry.RoomId]++;
            }
            if (entry.InstructorId > 0)
            {
                instructorBusy[$"{entry.InstructorId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
            }
            if (entry.GroupId > 0) 
            {
                if (entry.TimetableLabSubgroupId > 0 && subgroup != null)
                {
                    var subKey = $"{entry.GroupId}-Seq{subgroup.Sequence}-{entry.Day}";
                    if (!subgroupDayLoad.ContainsKey(subKey)) subgroupDayLoad[subKey] = 0;
                    subgroupDayLoad[subKey]++;
                    
                    subgroupBusy[$"{entry.GroupId}-Seq{subgroup.Sequence}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                    subgroupCourseDays.Add($"{entry.GroupId}-Seq{subgroup.Sequence}-{entry.Day}-{entry.CourseId}");
                }
                else
                {
                    var mainKey = $"{entry.GroupId}-{entry.Day}";
                    if (!groupDayLoad.ContainsKey(mainKey)) groupDayLoad[mainKey] = 0;
                    groupDayLoad[mainKey]++;
                    
                    groupBusy[$"{entry.GroupId}-{entry.Day}-{entry.TimeSlotId}"] = conflictStr;
                    groupCourseDays.Add($"{entry.GroupId}-{entry.Day}-{entry.CourseId}");
                }
            }
        }
        
        if (candidate.Instructor != null)
        {
            var instLoadKey = $"{candidate.Instructor.Id}-{candidate.Day}";
            if (!instructorDayLoad.ContainsKey(instLoadKey)) instructorDayLoad[instLoadKey] = 0;
            instructorDayLoad[instLoadKey] += entries.Count;
            
            if (!instructorUsageCount.ContainsKey(candidate.Instructor.Id)) instructorUsageCount[candidate.Instructor.Id] = 0;
            instructorUsageCount[candidate.Instructor.Id] += entries.Count;
        }

        scheduled.AddRange(entries);
        return new CandidateCommitResult { Success = true, CommittedEntries = entries };
    }

    private sealed class CandidateCommitResult
    {
        public bool Success { get; init; }
        public List<ScheduleEntry> CommittedEntries { get; init; } = new();
    }

    private sealed class AlternativePlacementResult
    {
        public bool IsValid { get; init; }
        public int Day { get; init; }
        public List<int> TimeSlotIds { get; init; } = new();
        public int? RoomId { get; init; }
        public string? RoomName { get; init; }
        public double Score { get; init; }
        public string? FailureReasonCode { get; init; }
    }

    /// <summary>
    /// Shared helper: validates that two time slots form a valid consecutive pair
    /// for a strict block of the given required combined duration.
    /// Used by Phase 2D, Pass 2, and Rebalancing to ensure identical validation.
    /// </summary>
    private static bool IsValidConsecutivePair(
        TimeSlot firstSlot,
        TimeSlot secondSlot,
        double requiredMinutes,
        double allowedGapMinutes,
        out double combinedMinutes,
        out double gapMinutes)
    {
        combinedMinutes = 0;
        gapMinutes = 0;

        if (firstSlot == null || secondSlot == null)
            return false;

        // Ensure chronological ordering
        if (secondSlot.StartTime <= firstSlot.StartTime)
            return false;

        gapMinutes = (secondSlot.StartTime - firstSlot.EndTime).TotalMinutes;

        // Reject overlapping slots (negative gap) and gaps exceeding the allowed maximum
        if (gapMinutes < 0 || gapMinutes > allowedGapMinutes)
            return false;

        combinedMinutes =
            (firstSlot.EndTime - firstSlot.StartTime).TotalMinutes +
            (secondSlot.EndTime - secondSlot.StartTime).TotalMinutes;

        return Math.Abs(combinedMinutes - requiredMinutes) <= ConsecutivePolicy.DurationToleranceMinutes;
    }

    /// <summary>
    /// Builds a stable logical-session key that identifies the complete scheduling demand
    /// rather than an individual ScheduleEntry row.
    /// Two entries belonging to the same atomic consecutive block share the same key.
    /// </summary>
    private static string GetLogicalSessionKey(
        ScheduleEntry entry,
        IReadOnlyList<ScheduleEntry> allEntries,
        List<TimeSlot> activeTimeSlots,
        IReadOnlyList<CourseOffering> offerings)
    {
        return entry.LogicalSessionKey;
    }
    /// <summary>
    /// Marks intersected protected windows as ViolatedByPractical.
    /// Called only AFTER the practical session has been committed to scheduled list.
    /// </summary>
    private void MarkIntersectedWindowsAsViolated(
        List<ProtectedConsecutiveWindow> allProtectedWindows,
        ScheduleCandidate candidate,
        Group group,
        Course course)
    {
        var intersected = allProtectedWindows.Where(w =>
            w.Status == "Reserved" &&
            w.Day == candidate.Day &&
            candidate.OccupiedSlotIds.Any(id => w.FirstSlotId == id || w.SecondSlotId == id) &&
            (
                w.GroupId == group.Id ||
                (candidate.Instructor != null && w.InstructorId == candidate.Instructor.Id) ||
                w.PreferredRoomId == candidate.Room.Id
            )
        ).ToList();

        foreach (var violatedWindow in intersected)
        {
            violatedWindow.Status = "ViolatedByPractical";
            violatedWindow.ViolationDetails = $"Window intersected by practical session of {course.Code} (Group {group.Name}).";
        }
    }

    private static void GenerateRebalancingSuggestions(
        SessionDiagnosticMatrix diagMatrix, 
        Course course, 
        Group group, 
        int duration, 
        List<DayOfWeekEnum> days, 
        List<TimeSlot> activeTimeSlots, 
        List<ScheduleEntry> scheduled, 
        GenerationOptions options, 
        IReadOnlyList<CourseOffering> offerings, 
        IReadOnlyList<Group> groups, 
        List<Instructor> candidateInstructors,
        List<Room> activeRooms,
        List<ProtectedConsecutiveWindow> allProtectedWindows,
        IReadOnlyList<InstructorAvailability> availability)
    {
        var allEntries = scheduled.Concat(options.ExistingEntries).ToList();
        double requiredBlockMinutes = duration * 2.0;

        foreach (var day in days)
        {
            for (int s1 = 0; s1 < activeTimeSlots.Count - 1; s1++)
            {
                var slot1 = activeTimeSlots[s1];
                var slot2 = activeTimeSlots[s1 + 1];
                if (!IsValidConsecutivePair(slot1, slot2, requiredBlockMinutes, ConsecutivePolicy.AllowedGapMinutes, out _, out _))
                    continue;

                // Find all entries blocking this pair for our failed session's group/instructors
                var blockerEntries = allEntries.Where(e =>
                    e.Day == day && (e.TimeSlotId == slot1.Id || e.TimeSlotId == slot2.Id) &&
                    (
                        e.GroupId == group.Id ||
                        (e.InstructorId != null && candidateInstructors.Any(ci => ci.Id == e.InstructorId))
                    )
                ).ToList();

                if (!blockerEntries.Any()) continue;

                // Group by LogicalSessionKey to count logical blockers, not individual rows
                var logicalGroups = blockerEntries
                    .GroupBy(e => e.LogicalSessionKey)
                    .ToList();

                // Only suggest rebalancing when exactly one logical blocker occupies this pair
                if (logicalGroups.Count != 1) continue;

                var logicalBlocker = logicalGroups[0];
                var blockerSessionEntries = allEntries.Where(e => e.LogicalSessionKey == logicalBlocker.Key).ToList(); // All rows of this logical session across the schedule
                var representative = blockerSessionEntries.First();
                bool isConsecutiveBlocker = blockerSessionEntries.Count > 1;

                // Determine non-movable classification using explicit metadata
                bool isMovable = true;
                string? reasonCode = null;

                bool isFromExisting = representative.Id > 0 &&
                    options.ExistingEntries.Any(e => e.Id == representative.Id);
                    
                bool isAmbiguous = isFromExisting && representative.LogicalSessionKey.StartsWith("legacy:ambiguous");
                bool isManuallyFixed = representative.IsManualOverride;

                if (isAmbiguous)
                {
                    isMovable = false;
                    reasonCode = "Rebalancing.AmbiguousLegacySession";
                }
                else if (isManuallyFixed)
                {
                    isMovable = false;
                    reasonCode = "Rebalancing.FixedManual";
                }
                else if (isFromExisting)
                {
                    isMovable = false;
                    
                    if (representative.Timetable != null && representative.Timetable.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Published)
                        reasonCode = "Rebalancing.PublishedTimetable";
                    else if (representative.Timetable != null && representative.Timetable.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Approved)
                        reasonCode = "Rebalancing.LockedTimetable";
                    else
                        reasonCode = "Rebalancing.ExternalReservation";
                }

                var blockerCourse = offerings.FirstOrDefault(o => o.Course.Id == representative.CourseId)?.Course;
                var blockerOffering = offerings.FirstOrDefault(o => o.Course.Id == representative.CourseId);
                var blockerGroup = groups.FirstOrDefault(g => g.Id == representative.GroupId);

                var opportunity = new RebalancingOpportunity
                {
                    FailedCourseCode = course.Code,
                    FailedGroupName = group.Name,
                    TargetDay = (int)day,
                    TargetDayName = day.ToString(),
                    TargetFirstSlotId = slot1.Id,
                    TargetFirstSlotName = slot1.Name,
                    TargetSecondSlotId = slot2.Id,
                    TargetSecondSlotName = slot2.Name,
                    BlockingSessionId = representative.Id,
                    BlockingCourse = blockerCourse?.Code ?? "",
                    BlockingGroup = blockerGroup?.Name ?? "",
                    IsMovable = isMovable,
                    CannotMoveReasonCode = reasonCode
                };

                if (isMovable && blockerOffering != null && blockerGroup != null && blockerCourse != null)
                {
                    // Full alternative validation
                    var blockerEntryIds = new HashSet<int>(blockerSessionEntries.Where(e => e.Id > 0).Select(e => e.Id));
                    var blockerLogicalKey = logicalBlocker.Key;

                    var reqRoomType = representative.IsPractical
                        ? (blockerOffering.PracticalRoomType ?? RoomType.Lab)
                        : (blockerOffering.TheoryRoomType ?? blockerCourse.RequiredRoomType ?? RoomType.LectureHall);
                    if (representative.IsPractical && (reqRoomType == RoomType.LectureHall || reqRoomType == RoomType.Auditorium))
                        reqRoomType = RoomType.Lab;

                    var blockerSubgroup = representative.TimetableLabSubgroupId.HasValue
                        ? options.LabSubgroups.FirstOrDefault(ls => ls.Id == representative.TimetableLabSubgroupId.Value)
                        : null;
                    int requiredCapacity = blockerSubgroup?.StudentCount ?? blockerGroup.StudentsCount;

                    var bRooms = activeRooms.Where(r =>
                        (!options.RespectRoomType || RoomTypeHelper.IsCompatibleRoomType(reqRoomType, r.Type)) &&
                        (!options.RespectRoomCapacity || r.Capacity >= requiredCapacity) &&
                        (!options.RespectRoomFeatures || !blockerCourse.RequiresProjector || r.HasProjector) &&
                        (!options.RespectRoomFeatures || !blockerCourse.RequiresComputers || r.HasComputers)
                    ).ToList();

                    int altFound = 0;

                    // Calculate blocker's current day contribution for daily-hour simulation
                    int blockerDayContribution = blockerSessionEntries.Count;

                    foreach (var bDay in days)
                    {
                        if (altFound >= 3) break;

                        if (isConsecutiveBlocker)
                        {
                            // Consecutive blocker: must find a valid consecutive pair
                            for (int bs = 0; bs < activeTimeSlots.Count - 1; bs++)
                            {
                                if (altFound >= 3) break;
                                var bSlot1 = activeTimeSlots[bs];
                                var bSlot2 = activeTimeSlots[bs + 1];

                                int blockerDuration = Math.Max(30, blockerCourse.SessionDurationMinutes > 0 ? blockerCourse.SessionDurationMinutes : 90);
                                double blockerRequiredBlock = blockerDuration * 2.0;
                                if (!IsValidConsecutivePair(bSlot1, bSlot2, blockerRequiredBlock, ConsecutivePolicy.AllowedGapMinutes, out _, out _))
                                    continue;

                                // Skip the blocker's current placement
                                if (bDay == representative.Day)
                                {
                                    var currentSlotIds = blockerSessionEntries.Select(e => e.TimeSlotId).ToHashSet();
                                    if (currentSlotIds.Contains(bSlot1.Id) || currentSlotIds.Contains(bSlot2.Id))
                                        continue;
                                }

                                var altResult = ValidateAlternativePlacement(
                                    bDay, new[] { bSlot1, bSlot2 }, representative, blockerSessionEntries,
                                    blockerGroup, blockerCourse, blockerOffering, bRooms,
                                    allEntries, options, activeTimeSlots,
                                    allProtectedWindows, availability, blockerDayContribution);

                                if (altResult.IsValid && altResult.RoomId != null)
                                {
                                    opportunity.Alternatives.Add(new RebalancingAlternative
                                    {
                                        Day = (int)bDay,
                                        DayName = bDay.ToString(),
                                        FirstSlotId = bSlot1.Id,
                                        FirstSlotName = bSlot1.Name,
                                        SecondSlotId = bSlot2.Id,
                                        SecondSlotName = bSlot2.Name,
                                        RoomId = altResult.RoomId.Value,
                                        RoomName = altResult.RoomName ?? "",
                                        ImpactSummary = "Rebalancing.MoveRecommendation"
                                    });
                                    altFound++;
                                }
                            }
                        }
                        else
                        {
                            // Single-slot blocker
                            foreach (var bSlot in activeTimeSlots)
                            {
                                if (altFound >= 3) break;
                                if (bDay == representative.Day && bSlot.Id == representative.TimeSlotId) continue;

                                var altResult = ValidateAlternativePlacement(
                                    bDay, new[] { bSlot }, representative, blockerSessionEntries,
                                    blockerGroup, blockerCourse, blockerOffering, bRooms,
                                    allEntries, options, activeTimeSlots,
                                    allProtectedWindows, availability, blockerDayContribution);

                                if (altResult.IsValid && altResult.RoomId != null)
                                {
                                    opportunity.Alternatives.Add(new RebalancingAlternative
                                    {
                                        Day = (int)bDay,
                                        DayName = bDay.ToString(),
                                        FirstSlotId = bSlot.Id,
                                        FirstSlotName = bSlot.Name,
                                        RoomId = altResult.RoomId.Value,
                                        RoomName = altResult.RoomName ?? "",
                                        ImpactSummary = "Rebalancing.MoveRecommendation"
                                    });
                                    altFound++;
                                }
                            }
                        }
                    }

                    if (opportunity.Alternatives.Count == 0)
                    {
                        opportunity.IsMovable = false;
                        opportunity.CannotMoveReasonCode = isConsecutiveBlocker
                            ? "Rebalancing.NoValidAtomicAlternative"
                            : "Rebalancing.NoValidAlternative";
                    }
                }

                if (opportunity.IsMovable || !string.IsNullOrEmpty(opportunity.CannotMoveReasonCode))
                {
                    diagMatrix.RebalancingOpportunities.Add(opportunity);
                }
            }
        }
    }

    /// <summary>
    /// Full read-only validation of moving a blocker session to a proposed placement.
    /// Reuses the same constraint checks as the main scheduling passes.
    /// Temporarily excludes the blocker from occupancy without modifying real busy maps.
    /// </summary>
    private static AlternativePlacementResult ValidateAlternativePlacement(
        DayOfWeekEnum proposedDay,
        TimeSlot[] proposedSlots,
        ScheduleEntry representative,
        List<ScheduleEntry> blockerEntries,
        Group blockerGroup,
        Course blockerCourse,
        CourseOffering blockerOffering,
        List<Room> candidateRooms,
        List<ScheduleEntry> allEntries,
        GenerationOptions options,
        List<TimeSlot> activeTimeSlots,
        List<ProtectedConsecutiveWindow> allProtectedWindows,
        IReadOnlyList<InstructorAvailability> availability,
        int blockerDayContribution)
    {
        var blockerEntryIds = new HashSet<int>(blockerEntries.Where(e => e.Id > 0).Select(e => e.Id));

        // Build a simulated view: all entries MINUS the blocker's current entries
        // We do NOT modify the real collections
        bool IsBlockerEntry(ScheduleEntry e) =>
            (e.Id > 0 && blockerEntryIds.Contains(e.Id)) ||
            (e.Id == 0 && blockerEntries.Any(be => object.ReferenceEquals(e, be)));

        var repSubgroup = representative.TimetableLabSubgroupId.HasValue
            ? options.LabSubgroups.FirstOrDefault(ls => ls.Id == representative.TimetableLabSubgroupId.Value)
            : null;
        int? repSubgroupSeq = repSubgroup?.Sequence;
        var subgroupSeqLookup = options.LabSubgroups.ToDictionary(ls => ls.Id, ls => ls.Sequence);

        // 1. Group conflict check (all proposed slots)
        foreach (var slot in proposedSlots)
        {
            bool groupBusy = allEntries.Any(e =>
            {
                if (IsBlockerEntry(e)) return false;
                if (e.Day != proposedDay || e.TimeSlotId != slot.Id || e.GroupId != blockerGroup.Id) return false;
                if (representative.TimetableLabSubgroupId == null || e.TimetableLabSubgroupId == null) return true;
                if (e.TimetableLabSubgroupId == representative.TimetableLabSubgroupId) return true;
                if (repSubgroupSeq.HasValue && subgroupSeqLookup.TryGetValue(e.TimetableLabSubgroupId.Value, out var otherSeq))
                    return otherSeq == repSubgroupSeq.Value;
                return false;
            });
            if (groupBusy) return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "GroupBusy" };

            // Global group reservations
            if (options.GloballyReservedGroupSlots.ContainsKey($"{blockerGroup.Id}_{(int)proposedDay}_{slot.Id}"))
                return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "GroupReservedGlobally" };

            // Global subgroup reservations
            if (repSubgroupSeq.HasValue &&
                options.GloballyReservedSubgroupSlots.ContainsKey($"{blockerGroup.Id}_Seq{repSubgroupSeq.Value}_{(int)proposedDay}_{slot.Id}"))
                return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "SubgroupReservedGlobally" };
        }

        // 2. Instructor conflict + availability check
        if (representative.InstructorId.HasValue && representative.InstructorId.Value > 0)
        {
            int instId = representative.InstructorId.Value;
            foreach (var slot in proposedSlots)
            {
                bool instBusy = allEntries.Any(e =>
                    !IsBlockerEntry(e) &&
                    e.Day == proposedDay && e.TimeSlotId == slot.Id &&
                    e.InstructorId == instId);
                if (instBusy) return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "InstructorBusy" };

                // Global instructor reservations
                if (options.GloballyReservedInstructorSlots.ContainsKey($"{instId}_{(int)proposedDay}_{slot.Id}"))
                    return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "InstructorReservedGlobally" };

                // Instructor availability (consistent with main scheduler: missing records = unavailable when RespectInstructorAvailability is true)
                if (options.RespectInstructorAvailability)
                {
                    bool isAvailable = availability.Any(a =>
                        a.InstructorId == instId && a.Day == proposedDay &&
                        a.TimeSlotId == slot.Id && a.IsAvailable);
                    if (!isAvailable) return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "InstructorUnavailable" };
                }
            }
        }

        // 3. Max group daily hours check (subtract blocker's current contribution if same day)
        int currentDayLoad = allEntries.Count(e =>
            !IsBlockerEntry(e) &&
            e.Day == proposedDay && e.GroupId == blockerGroup.Id &&
            e.TimetableLabSubgroupId == null);
        // Add proposed slots
        int proposedTotal = currentDayLoad + proposedSlots.Length;
        if (proposedTotal * 1.5 > options.MaxHoursPerGroupPerDay)
            return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "MaxDailyHoursExceeded" };

        // 4. Protected windows (other owners)
        foreach (var slot in proposedSlots)
        {
            bool intersectsOtherWindow = allProtectedWindows.Any(w =>
                w.Status == "Reserved" &&
                w.Day == proposedDay &&
                (w.FirstSlotId == slot.Id || w.SecondSlotId == slot.Id) &&
                w.LogicalSessionKey != representative.LogicalSessionKey &&
                (w.GroupId == blockerGroup.Id ||
                 (representative.InstructorId.HasValue && w.InstructorId == representative.InstructorId.Value)));
            if (intersectsOtherWindow) return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "ProtectedWindowCollision" };
        }

        // 5. Find a valid room
        foreach (var room in candidateRooms)
        {
            bool roomFree = true;
            foreach (var slot in proposedSlots)
            {
                bool roomBusy = allEntries.Any(e =>
                    !IsBlockerEntry(e) &&
                    e.Day == proposedDay && e.TimeSlotId == slot.Id &&
                    e.RoomId == room.Id);
                if (roomBusy) { roomFree = false; break; }

                // Global room reservations
                if (options.GloballyReservedRoomSlots.ContainsKey($"{room.Id}_{(int)proposedDay}_{slot.Id}"))
                { roomFree = false; break; }

                // Protected room
                bool roomProtected = allProtectedWindows.Any(w =>
                    w.Status == "Reserved" && w.Day == proposedDay &&
                    (w.FirstSlotId == slot.Id || w.SecondSlotId == slot.Id) &&
                    w.PreferredRoomId == room.Id &&
                    w.LogicalSessionKey != representative.LogicalSessionKey);
                if (roomProtected) { roomFree = false; break; }
            }
            if (roomFree) return new AlternativePlacementResult { IsValid = true, Day = (int)proposedDay, TimeSlotIds = proposedSlots.Select(s => s.Id).ToList(), RoomId = room.Id, RoomName = room.Code };
        }

        return new AlternativePlacementResult { IsValid = false, FailureReasonCode = "NoValidRoom" };
    }
}
