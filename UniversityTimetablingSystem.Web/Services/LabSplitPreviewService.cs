using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Web.Services;

public interface ILabSplitPreviewService
{
    Task<LabSplitPreviewResultVm> GeneratePreviewAsync(LabSplitPreviewRequestVm m);
    string GenerateInputSignature(LabSplitPreviewRequestVm m);
    string GenerateInputSignatureFromReadiness(CheckReadinessRequest r);
}

public class LabSplitPreviewService : ILabSplitPreviewService
{
    private readonly AppDbContext _db;
    private readonly ITimetableCourseScopeService _scopeService;
    private readonly UniversityTimetablingSystem.Application.Interfaces.IStudentGroupEffectiveCountService _effectiveCountService;

    public LabSplitPreviewService(AppDbContext db, ITimetableCourseScopeService scopeService, UniversityTimetablingSystem.Application.Interfaces.IStudentGroupEffectiveCountService effectiveCountService)
    {
        _db = db;
        _scopeService = scopeService;
        _effectiveCountService = effectiveCountService;
    }

    public string GenerateInputSignature(LabSplitPreviewRequestVm m)
    {
        var data = new {
            m.ProgramId,
            m.SemesterId,
            m.StudyYear,
            SelectedGroups = m.SelectedGroupIds?.OrderBy(x => x).ToList() ?? new List<int>()
        };
        return ComputeHash(data);
    }

    public string GenerateInputSignatureFromReadiness(CheckReadinessRequest r)
    {
        var data = new {
            r.ProgramId,
            r.SemesterId,
            r.StudyYear,
            SelectedGroups = r.SelectedGroupIds?.OrderBy(x => x).ToList() ?? new List<int>()
        };
        return ComputeHash(data);
    }

    private string ComputeHash(object data)
    {
        var json = JsonSerializer.Serialize(data);
        using var sha256 = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }

    public async Task<LabSplitPreviewResultVm> GeneratePreviewAsync(LabSplitPreviewRequestVm m)
    {
        var result = new LabSplitPreviewResultVm();
        result.InputSignature = GenerateInputSignature(m);

        if (m.SelectedGroupIds == null || !m.SelectedGroupIds.Any())
        {
            result.GlobalWarnings.Add("No groups selected.");
            return result;
        }

        result.GlobalWarnings.Add("Recommended labs are preview only and final scheduling may vary.");
        result.GlobalWarnings.Add("Existing resource-holding timetables may reduce available lab slots.");

        var activeRooms = await _db.Rooms.AsNoTracking()
            .Include(r => r.BuildingRef)
            .Where(r => r.IsActive && r.Capacity > 0)
            .ToListAsync();

        var scopeResult = await _scopeService.GetScopedCoursesAsync(m.ProgramId, m.StudyYear ?? 1, m.SemesterId, m.SelectedGroupIds);
        var practicalOfferings = scopeResult.CourseOfferings.Where(o => o.PracticalHours > 0).ToList();

        result.TotalPracticalCourses = practicalOfferings.Count;

        if (!practicalOfferings.Any())
        {
            result.GlobalWarnings.Add("No practical/lab courses found for the selected criteria.");
            return result;
        }

        var selectedGroups = await _db.Groups.AsNoTracking().Where(g => m.SelectedGroupIds.Contains(g.Id)).ToListAsync();

        foreach (var offering in practicalOfferings)
        {
            var course = offering.Course;
            var courseVm = new LabSplitCourseItemVm
            {
                CourseId = course.Id,
                CourseCode = course.Code,
                CourseName = course.NameEn,
                SessionType = course.Type == CourseType.Both ? "Theory & Practical" : course.Type.ToString(),
                TheoryHours = offering.LectureHours,
                TutorialHours = offering.TutorialHours,
                PracticalHours = offering.PracticalHours,
                SessionsPerWeek = (offering.LectureHours + offering.TutorialHours) > 0 ? (int)Math.Ceiling((offering.LectureHours + offering.TutorialHours) / 2.0) : 0,
                PracticalSessionsPerWeek = offering.PracticalHours > 0 ? (int)Math.Ceiling(offering.PracticalHours / 2.0) : 0,
                SessionDurationMinutes = course.SessionDurationMinutes,
                RequiredRoomType = offering.PracticalRoomType?.ToString()
            };

            if (course.Type == CourseType.Both)
            {
                courseVm.CourseWarnings.Add("Course is marked Both; only practical/lab sessions should use lab splits in later phases.");
            }

            // Do NOT force PracticalInstructorId here for component-based assignment.
            // Just show the list of available practical instructors as a string for the UI.
            // The Scheduler will dynamically pick from these candidates.
            var practicalInstructors = await _db.CourseInstructors
                .Include(ci => ci.Instructor)
                .Where(ci => ci.CourseId == course.Id && ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical)
                .Select(ci => ci.Instructor.NameEn)
                .ToListAsync();

            courseVm.PracticalInstructorId = null; // NEVER force a single practical instructor for scheduling

            if (practicalInstructors.Any())
            {
                courseVm.PracticalInstructorName = string.Join(", ", practicalInstructors);
            }
            else
            {
                courseVm.PracticalInstructorName = null;
                courseVm.CourseWarnings.Add("No practical instructors assigned in Component-Based assignments.");
            }

            // Suitable labs
            var requiredRoomType = offering.PracticalRoomType ?? RoomType.Lab;
            var suitableLabs = activeRooms.Where(r => r.Type == requiredRoomType).OrderBy(r => r.Capacity).ToList();

            if (!suitableLabs.Any())
            {
                courseVm.CourseWarnings.Add("No suitable labs found.");
            }
            else
            {
                courseVm.SuitableLabsCount = suitableLabs.Count;
                courseVm.MinLabCapacity = suitableLabs.First().Capacity;
                courseVm.MaxLabCapacity = suitableLabs.Last().Capacity;
                courseVm.EffectiveLabCapacity = courseVm.MaxLabCapacity; // Max Capacity approach
            }

            var effectiveGroups = selectedGroups.Where(g => offering.EffectiveGroupIds.Contains(g.Id)).ToList();
            foreach (var group in effectiveGroups)
            {
                int effectiveCount = await _effectiveCountService.GetEffectiveStudentCountAsync(group.Id, m.TimetableId);

                var groupVm = new LabSplitGroupItemVm
                {
                    GroupId = group.Id,
                    MainGroupName = group.Name,
                    StudentCount = effectiveCount
                };

                if (courseVm.EffectiveLabCapacity == 0)
                {
                    groupVm.NeedsSplit = false;
                }
                else if (effectiveCount <= courseVm.EffectiveLabCapacity)
                {
                    groupVm.NeedsSplit = false;
                    var recommendedLab = suitableLabs.FirstOrDefault(r => r.Capacity >= effectiveCount);
                    if (recommendedLab != null)
                    {
                        groupVm.RecommendedRoomId = recommendedLab.Id;
                        groupVm.RecommendedLabCode = recommendedLab.Code;
                        groupVm.RecommendedRoomName = recommendedLab.Name;
                        groupVm.BuildingName = recommendedLab.BuildingRef?.NameEn ?? recommendedLab.Building;
                        groupVm.FloorName = recommendedLab.Floor.ToString();
                        groupVm.RoomType = recommendedLab.Type.ToString();
                        groupVm.RecommendedLabCapacity = recommendedLab.Capacity;
                        groupVm.WastedSeats = recommendedLab.Capacity - effectiveCount;
                    }
                }
                else
                {
                    groupVm.NeedsSplit = true;
                    result.GroupsNeedingSplit++;
                    
                    // Greedy Split
                    int remainingStudents = effectiveCount;
                    int splitIndex = 1;

                    while (remainingStudents > 0)
                    {
                        int currentSubgroupSize = System.Math.Min(remainingStudents, courseVm.EffectiveLabCapacity);
                        
                        var subgroup = new LabSubgroupPreviewItemVm
                        {
                            Sequence = splitIndex,
                            SubgroupName = $"{group.Name}-{(course.Type == CourseType.Practical ? "P" : "L")}{splitIndex}",
                            StudentCount = currentSubgroupSize
                        };

                        var recommendedLab = suitableLabs.FirstOrDefault(r => r.Capacity >= currentSubgroupSize);
                        if (recommendedLab != null)
                        {
                            subgroup.RecommendedRoomId = recommendedLab.Id;
                            subgroup.RecommendedLabCode = recommendedLab.Code;
                            subgroup.RecommendedRoomName = recommendedLab.Name;
                            subgroup.BuildingName = recommendedLab.BuildingRef?.NameEn ?? recommendedLab.Building;
                            subgroup.FloorName = recommendedLab.Floor.ToString();
                            subgroup.RoomType = recommendedLab.Type.ToString();
                            subgroup.RecommendedLabCapacity = recommendedLab.Capacity;
                            subgroup.WastedSeats = recommendedLab.Capacity - currentSubgroupSize;
                            
                            result.TotalWastedSeats += subgroup.WastedSeats;

                            // High Waste Warning per subgroup
                            if (subgroup.WastedSeats > 0 && remainingStudents == currentSubgroupSize && currentSubgroupSize < courseVm.EffectiveLabCapacity)
                            {
                                subgroup.Warning = "No smaller lab found for the remaining subgroup; seat waste may be high.";
                            }
                        }
                        else
                        {
                            subgroup.Warning = "No suitable lab can fit this subgroup.";
                        }

                        if (remainingStudents == currentSubgroupSize && remainingStudents < courseVm.EffectiveLabCapacity && splitIndex > 1)
                        {
                            if (string.IsNullOrEmpty(subgroup.Warning))
                            {
                                subgroup.Warning = "Remainder subgroup created to reduce unnecessary balanced splitting.";
                            }
                        }

                        groupVm.Subgroups.Add(subgroup);
                        remainingStudents -= currentSubgroupSize;
                        splitIndex++;
                        result.TotalSubgroups++;
                    }
                    
                    groupVm.SplitCount = groupVm.Subgroups.Count;
                }

                courseVm.Groups.Add(groupVm);
            }

            result.Courses.Add(courseVm);
        }

        return result;
    }
}
