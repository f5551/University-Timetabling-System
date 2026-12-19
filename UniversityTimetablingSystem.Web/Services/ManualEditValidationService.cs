using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Web.Services;

public class ManualEditValidationService : IManualEditValidationService
{
    private readonly AppDbContext _db;
    private readonly ITimetableCourseScopeService _scopeService;
    private readonly UniversityTimetablingSystem.Application.Interfaces.IStudentGroupEffectiveCountService _effectiveCountService;

    public ManualEditValidationService(AppDbContext db, ITimetableCourseScopeService scopeService, UniversityTimetablingSystem.Application.Interfaces.IStudentGroupEffectiveCountService effectiveCountService)
    {
        _db = db;
        _scopeService = scopeService;
        _effectiveCountService = effectiveCountService;
    }

    public async Task<ManualEditValidationResult> ValidateSessionAsync(SessionFormVm m)
    {
        var result = new ManualEditValidationResult();

        // 1. Missing Required Data (Critical)
        if (m.TimetableId <= 0 || m.CourseId <= 0 || m.GroupId <= 0 || m.RoomId <= 0 || m.TimeSlotId <= 0)
        {
            AddIssue(result, "Critical", "MissingData", "Required scheduling data is missing.", null, null, "Validation");
            return result;
        }

        var timetable = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == m.TimetableId);
        if (timetable == null)
        {
            AddIssue(result, "Critical", "InvalidTimetable", "Timetable not found.", null, null, "Validation");
            return result;
        }

        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == m.RoomId);
        var instructor = m.InstructorId.HasValue ? await _db.Instructors.AsNoTracking().FirstOrDefaultAsync(i => i.Id == m.InstructorId.Value) : null;
        var group = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == m.GroupId);
        var course = await _db.Courses.AsNoTracking().Include(c => c.CourseInstructors).FirstOrDefaultAsync(c => c.Id == m.CourseId);
        var subgroup = m.TimetableLabSubgroupId.HasValue ? await _db.TimetableLabSubgroups.AsNoTracking().FirstOrDefaultAsync(s => s.Id == m.TimetableLabSubgroupId.Value) : null;

        var selectedGroupIds = string.IsNullOrWhiteSpace(timetable.SelectedGroupIds) ? new List<int>() : timetable.SelectedGroupIds.Split(',').Select(x => int.TryParse(x, out var parsed) ? parsed : 0).Where(x => x > 0).ToList();
        var scopeResult = await _scopeService.GetScopedCoursesAsync(timetable.ProgramId ?? 0, timetable.StudyYear ?? 0, timetable.SemesterId, selectedGroupIds);
        var offering = scopeResult.CourseOfferings.FirstOrDefault(o => o.Course.Id == m.CourseId);

        var isPracticalSession = m.SessionType == CourseType.Practical || m.TimetableLabSubgroupId.HasValue;

        if (m.InstructorId.HasValue && course != null && course.CourseInstructors != null)
        {
            var expectedInstType = isPracticalSession ? UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical : UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory;
            if (!course.CourseInstructors.Any(ci => ci.InstructorId == m.InstructorId.Value && ci.SessionType == expectedInstType))
            {
                var msg = isPracticalSession 
                    ? "Selected instructor is not assigned to Practical/Lab sessions for this course." 
                    : "Selected instructor is not assigned to Theory/Tutorial sessions for this course.";
                AddIssue(result, "Critical", "InvalidInstructorAssignment", msg, "Instructor", null, "Instructor Validation");
            }
        }

        // Time calculations for overlap
        var allTimeSlots = await _db.TimeSlots.AsNoTracking().OrderBy(t => t.OrderIndex).ToListAsync();
        var targetSlot = allTimeSlots.FirstOrDefault(t => t.Id == m.TimeSlotId);
        if (targetSlot == null)
        {
            AddIssue(result, "Critical", "InvalidTimeSlot", "Target time slot not found.", "Timetable", null, "Validation");
            return result;
        }

        double mDuration = double.TryParse(m.DurationMinutes ?? "120", out double d) ? d : 120;
        var targetStart = targetSlot.StartTime;
        var targetEnd = targetStart.Add(TimeSpan.FromMinutes(mDuration));

        // Fetch local conflicting entries
        var allLocalEntries = await _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.TimetableLabSubgroup)
            .Where(e => e.TimetableId == m.TimetableId 
                     && e.Day == m.Day 
                     && (!m.Id.HasValue || e.Id != m.Id.Value))
            .ToListAsync();

        var localEntries = allLocalEntries.Where(e => {
            var s = allTimeSlots.FirstOrDefault(t => t.Id == e.TimeSlotId);
            if (s == null) return false;
            var eStart = s.StartTime;
            var eEnd = eStart.Add(TimeSpan.FromMinutes(e.DurationMinutes > 0 ? e.DurationMinutes : 120));
            return targetStart < eEnd && targetEnd > eStart;
        }).ToList();

        // Fetch global conflicting entries
        var resourceHoldingStatuses = TimetableStatusHelper.ResourceHoldingStatuses;
        var allGlobalEntries = await _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.Timetable)
            .Include(e => e.Course)
            .Include(e => e.Instructor)
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .Where(e => e.Timetable != null
                     && e.Timetable.SemesterId == timetable.SemesterId
                     && e.TimetableId != timetable.Id
                     && resourceHoldingStatuses.Contains(e.Timetable.Status)
                     && e.Day == m.Day)
            .ToListAsync();

        var globalEntries = allGlobalEntries.Where(e => {
            var s = allTimeSlots.FirstOrDefault(t => t.Id == e.TimeSlotId);
            if (s == null) return false;
            var eStart = s.StartTime;
            var eEnd = eStart.Add(TimeSpan.FromMinutes(e.DurationMinutes > 0 ? e.DurationMinutes : 120));
            return targetStart < eEnd && targetEnd > eStart;
        }).ToList();

        // 2. Room Double Booking
        var localRoomConflict = localEntries.FirstOrDefault(e => e.RoomId == m.RoomId);
        if (localRoomConflict != null)
        {
            AddIssue(result, "Critical", "RoomDoubleBooking", "The room is already used in this time slot locally.", "Room", localRoomConflict.Id, "Current Timetable");
        }
        else
        {
            var globalRoomConflict = globalEntries.FirstOrDefault(e => e.RoomId == m.RoomId);
            if (globalRoomConflict != null)
            {
                var msg = $"Room is already reserved by:\nTimetable: {globalRoomConflict.Timetable?.Name}\nStatus: {globalRoomConflict.Timetable?.Status}\nCourse: {globalRoomConflict.Course?.NameEn}\nInstructor: {globalRoomConflict.Instructor?.NameEn}\nGroup: {globalRoomConflict.Group?.Name}";
                AddIssue(result, "Critical", "GlobalRoomDoubleBooking", msg, "Room", globalRoomConflict.Id, "Other Timetable");
            }
        }

        // 3. Instructor Double Booking
        if (m.InstructorId.HasValue)
        {
            var localInstructorConflict = localEntries.FirstOrDefault(e => e.InstructorId == m.InstructorId.Value);
            if (localInstructorConflict != null)
            {
                AddIssue(result, "Critical", "InstructorDoubleBooking", "The instructor is already teaching in this time slot locally.", "Instructor", localInstructorConflict.Id, "Current Timetable");
            }
            else
            {
                var globalInstructorConflict = globalEntries.FirstOrDefault(e => e.InstructorId == m.InstructorId.Value);
                if (globalInstructorConflict != null)
                {
                    var msg = $"Instructor is already teaching in:\nTimetable: {globalInstructorConflict.Timetable?.Name}\nStatus: {globalInstructorConflict.Timetable?.Status}\nCourse: {globalInstructorConflict.Course?.NameEn}\nGroup: {globalInstructorConflict.Group?.Name}";
                    AddIssue(result, "Critical", "GlobalInstructorDoubleBooking", msg, "Instructor", globalInstructorConflict.Id, "Other Timetable");
                }
            }
        }

        // 4. Student Group Double Booking
        // Check local
        foreach (var entry in localEntries.Where(e => e.GroupId == m.GroupId))
        {
            if (!isPracticalSession && !entry.IsPractical) // Theory vs Theory
            {
                AddIssue(result, "Critical", "StudentGroupDoubleBooking", "The student group already has a theory session in this time slot.", "Group", entry.Id, "Current Timetable");
                break;
            }
            else if (!isPracticalSession && entry.IsPractical) // Theory vs Practical
            {
                AddIssue(result, "Critical", "StudentGroupDoubleBooking", "The main group cannot have a theory session while a lab subgroup is active.", "Group", entry.Id, "Current Timetable");
                break;
            }
            else if (isPracticalSession && !entry.IsPractical) // Practical vs Theory
            {
                AddIssue(result, "Critical", "StudentGroupDoubleBooking", "The lab subgroup cannot have a session while the main group has a theory session.", "Group", entry.Id, "Current Timetable");
                break;
            }
            else // Practical vs Practical
            {
                if ((subgroup == null && entry.TimetableLabSubgroup == null) ||
                    (subgroup != null && entry.TimetableLabSubgroup != null && subgroup.Sequence == entry.TimetableLabSubgroup.Sequence))
                {
                    AddIssue(result, "Critical", "StudentGroupDoubleBooking", "The specific lab subgroup already has a session in this time slot.", "Group", entry.Id, "Current Timetable");
                    break;
                }
            }
        }

        // Check global group conflicts
        foreach (var entry in globalEntries.Where(e => e.GroupId == m.GroupId))
        {
            var baseMsg = $"\nTimetable: {entry.Timetable?.Name}\nStatus: {entry.Timetable?.Status}\nCourse: {entry.Course?.NameEn}\nInstructor: {entry.Instructor?.NameEn}";
            
            if (!isPracticalSession && !entry.IsPractical) // Theory vs Theory
            {
                AddIssue(result, "Critical", "GlobalStudentGroupDoubleBooking", $"The student group is already taking a theory session:{baseMsg}", "Group", entry.Id, "Other Timetable");
                break;
            }
            else if (!isPracticalSession && entry.IsPractical) // Theory vs Practical
            {
                AddIssue(result, "Critical", "GlobalStudentGroupDoubleBooking", $"The main group cannot have a theory session while a lab subgroup is active:{baseMsg}", "Group", entry.Id, "Other Timetable");
                break;
            }
            else if (isPracticalSession && !entry.IsPractical) // Practical vs Theory
            {
                AddIssue(result, "Critical", "GlobalStudentGroupDoubleBooking", $"The lab subgroup cannot have a session while the main group has a theory session:{baseMsg}", "Group", entry.Id, "Other Timetable");
                break;
            }
            else // Practical vs Practical
            {
                if ((subgroup == null && entry.TimetableLabSubgroup == null) ||
                    (subgroup != null && entry.TimetableLabSubgroup != null && subgroup.Sequence == entry.TimetableLabSubgroup.Sequence))
                {
                    AddIssue(result, "Critical", "GlobalStudentGroupDoubleBooking", $"The specific lab subgroup is busy:{baseMsg}", "Group", entry.Id, "Other Timetable");
                    break;
                }
            }
        }

        // 5. Inactive Room (Critical)
        if (room == null || !room.IsActive)
        {
            AddIssue(result, "Critical", "InactiveRoom", "The selected room is inactive.", "Room", null, "Room Validation");
        }

        // 6. Inactive Instructor (Critical)
        if (m.InstructorId.HasValue && (instructor == null || !instructor.IsActive))
        {
            AddIssue(result, "Critical", "InactiveInstructor", "The selected instructor is inactive.", "Instructor", null, "Instructor Validation");
        }

        // 7. Invalid Day (Critical)
        var allowedDays = timetable.GetAllowedDaysList();
        if (allowedDays.Any() && !allowedDays.Contains(m.Day))
        {
            AddIssue(result, "Critical", "InvalidDay", "The selected day is not allowed for this timetable.", "Timetable", null, "Timetable Rules");
        }

        // 8. Invalid TimeSlot (Critical)
        if (!string.IsNullOrEmpty(timetable.AllowedTimeSlotIds))
        {
            var allowedTimeSlots = timetable.AllowedTimeSlotIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
            if (allowedTimeSlots.Any() && !allowedTimeSlots.Contains(m.TimeSlotId))
            {
                AddIssue(result, "Critical", "InvalidTimeSlot", "The selected time slot is not allowed for this timetable.", "Timetable", null, "Timetable Rules");
            }
        }

        // 9. Instructor Availability Check
        if (timetable.RespectInstructorAvailability && m.InstructorId.HasValue)
        {
            var instAvailList = await _db.InstructorAvailability.AsNoTracking()
                .Where(a => a.InstructorId == m.InstructorId.Value).ToListAsync();
            
            if (instAvailList.Any())
            {
                bool isAvail = instAvailList.Any(a => a.Day == m.Day && a.TimeSlotId == m.TimeSlotId && a.IsAvailable);
                // Simple slot check is maintained for availability per original logic.
                if (!isAvail)
                {
                    AddIssue(result, "Critical", "InstructorAvailabilityViolation", $"{instructor?.NameEn ?? "Instructor"} is not marked as available at this time.", "Instructor", null, "Instructor Availability");
                }
            }
        }

        // 10. Room Capacity Violation
        int groupEffectiveCount = group != null ? await _effectiveCountService.GetEffectiveStudentCountAsync(group.Id, m.TimetableId) : 0;
        int requiredCapacity = subgroup != null ? subgroup.StudentCount : groupEffectiveCount;
        if (room != null && requiredCapacity > room.Capacity && room.Capacity > 0)
        {
            string groupDesc = isPracticalSession && subgroup != null ? $"Lab Subgroup {subgroup.Name}" : $"Group {group?.Name}";
            AddIssue(result, "Critical", "RoomCapacityViolation", $"{groupDesc} has {requiredCapacity} students but Room capacity is {room.Capacity}.", "Room", null, "Room Capacity");
        }

        // 11. Room Type Violation
        RoomType expectedType = RoomType.LectureHall;
        if (course != null && room != null)
        {
            expectedType = isPracticalSession ? (offering?.PracticalRoomType ?? course.PracticalRoomType ?? RoomType.Lab) : (offering?.TheoryRoomType ?? course.TheoryRoomType ?? course.RequiredRoomType ?? RoomType.LectureHall);
            if (isPracticalSession && (expectedType == RoomType.LectureHall || expectedType == RoomType.Auditorium))
            {
                expectedType = RoomType.Lab;
            }
            if (!RoomTypeHelper.IsCompatibleRoomType(expectedType, room.Type))
            {
                AddIssue(result, "Critical", "RoomTypeViolation", $"Room type mismatch. Expected {RoomTypeHelper.GetNormalizedName(expectedType)}.", "Room", null, "Room Type");
            }
        }

        // 12. Suggest Rooms Logic
        // ONLY if there are NO Instructor or Group critical conflicts
        bool hasNonRoomCriticalConflicts = result.Issues.Any(i => 
            i.Severity == "Critical" && 
            i.Code != "RoomDoubleBooking" && 
            i.Code != "GlobalRoomDoubleBooking" && 
            i.Code != "RoomCapacityViolation" && 
            i.Code != "RoomTypeViolation" && 
            i.Code != "InactiveRoom");

        if (hasNonRoomCriticalConflicts)
        {
            AddIssue(result, "Warning", "SuggestionBlocked", "Changing the room will not solve this issue because the instructor or group is also busy.", "Room", null, "Room Suggestion");
        }
        else if (result.HasCriticalConflicts || result.Issues.Any(i => i.Code == "RoomCapacityViolation" || i.Code == "RoomTypeViolation"))
        {
            var busyRoomIds = localEntries.Select(e => e.RoomId).Concat(globalEntries.Select(e => e.RoomId)).ToHashSet();
            
            var roomUsageCounts = await _db.ScheduleEntries
                .Where(e => e.TimetableId == timetable.Id)
                .GroupBy(e => e.RoomId)
                .Select(g => new { RoomId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RoomId, x => x.Count);

            var allActiveRooms = await _db.Rooms.AsNoTracking().Where(r => r.IsActive).ToListAsync();
            var availableRooms = allActiveRooms
                .Where(r => !busyRoomIds.Contains(r.Id))
                .Where(r => r.Capacity >= requiredCapacity)
                .Where(r => RoomTypeHelper.IsCompatibleRoomType(expectedType, r.Type))
                .OrderBy(r => r.Type == expectedType ? 0 : 1) // Prioritize exact match
                .ThenBy(r => roomUsageCounts.ContainsKey(r.Id) ? roomUsageCounts[r.Id] : 0) // Least used globally in timetable
                .ThenBy(r => r.Capacity - requiredCapacity) // Least wasted capacity
                .Take(5)
                .ToList();

            foreach (var r in availableRooms)
            {
                result.SuggestedRooms.Add(new SuggestedRoomVm
                {
                    RoomId = r.Id,
                    RoomName = r.Name,
                    Capacity = r.Capacity,
                    Type = r.Type.ToString()
                });
            }

            if (!availableRooms.Any())
            {
                AddIssue(result, "Warning", "NoSuggestedRooms", "No suitable alternative rooms are available for this time slot.", "Room", null, "Room Suggestion");
            }
        }

        return result;
    }

    private void AddIssue(ManualEditValidationResult result, string severity, string code, string message, string? relatedEntity = null, int? relatedScheduleEntryId = null, string? conflictSource = null)
    {
        result.Issues.Add(new ManualEditIssue
        {
            Severity = severity,
            Code = code,
            Message = message,
            RelatedEntity = relatedEntity,
            RelatedScheduleEntryId = relatedScheduleEntryId,
            ConflictSource = conflictSource
        });

        if (severity == "Critical")
        {
            result.HasCriticalConflicts = true;
        }
    }
}
