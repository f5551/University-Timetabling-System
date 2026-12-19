namespace UniversityTimetablingSystem.Web.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

public class TimetableCourseScopeService : ITimetableCourseScopeService
{
    private readonly AppDbContext _db;
    private readonly ILogger<TimetableCourseScopeService> _logger;

    public TimetableCourseScopeService(AppDbContext db, ILogger<TimetableCourseScopeService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<CourseScopeResult> GetScopedCoursesAsync(int programId, int studyYear, int semesterId, List<int> selectedGroupIds, int? timetableId = null)
    {
        selectedGroupIds ??= new List<int>();
        var result = new CourseScopeResult
        {
            SelectedGroupIds = selectedGroupIds
        };

        if (programId <= 0 || studyYear <= 0 || semesterId <= 0)
        {
            _logger.LogWarning("TimetableCourseScopeService: Invalid parameters provided (ProgramId={ProgramId}, StudyYear={StudyYear}, SemesterId={SemesterId}). Returning empty scope.", programId, studyYear, semesterId);
            return result;
        }

        // Fetch all active courses with necessary navigation properties
        var allCourses = await _db.Courses.AsNoTracking()
            .Include(c => c.CourseGroups)
            .Include(c => c.CoursePrograms)
            .Include(c => c.CourseSemesters)
            .Include(c => c.ProgramCoursePlanItems)
            .Include(c => c.CourseInstructors).ThenInclude(ci => ci.Instructor)
            .Where(c => c.IsActive)
            .ToListAsync();

        var scopedOfferings = new List<CourseOffering>();

        foreach (var course in allCourses)
        {
            bool isIncluded = false;
            string source = string.Empty;
            string reason = string.Empty;

            bool programMatch = false;
            bool yearMatch = false;
            bool semesterMatch = false;
            bool active = course.IsActive;

            // 1. Path A: Official Plan Match
            var planItemsForProgram = course.ProgramCoursePlanItems?.Where(p => p.ProgramId == programId && p.IsActive).ToList() ?? new List<ProgramCoursePlanItem>();
            var exactPlanMatches = planItemsForProgram.Where(p => (p.SemesterId == null || p.SemesterId == semesterId) && p.StudyYear == studyYear).ToList();

            if (exactPlanMatches.Any())
            {
                programMatch = true;
                yearMatch = true;
                semesterMatch = true;
                if (active) 
                {
                    isIncluded = true;
                    source = "ProgramCoursePlanItems";
                    reason = "Matched Official Plan";
                    result.TotalOfficialPlanItems++;
                }
                else
                {
                    reason = "Excluded: Course is inactive.";
                }
            }
            // 2. Path B: Strict Legacy Fallback
            else
            {
                // Only consider Legacy if it's explicitly linked to this Program
                programMatch = course.CoursePrograms?.Any(cp => cp.ProgramId == programId) == true || planItemsForProgram.Any();
                if (programMatch)
                {
                    semesterMatch = course.CourseSemesters?.Any(cs => cs.SemesterId == semesterId) ?? false;
                    yearMatch = (course.StudyYear == studyYear);

                    if (semesterMatch && yearMatch)
                    {
                        if (active)
                        {
                            isIncluded = true;
                            source = "Strict Legacy Fallback";
                            reason = "Matched Strict Legacy Criteria";
                            result.TotalStrictLegacyItems++;
                        }
                        else
                        {
                            reason = "Excluded: Course is inactive.";
                        }
                    }
                    else
                    {
                        reason = "Excluded: Strict Legacy mismatch (Requires exact Program, Semester, Year).";
                    }
                }
                else
                {
                    reason = "Excluded: No relation to this Program.";
                }
            }

            // 3. Effective Groups Calculation
            var effectiveGroupIds = new List<int>();
            var warnings = new List<string>();

            if (isIncluded)
            {
                if (course.CourseGroups != null && course.CourseGroups.Any())
                {
                    var courseGroupIds = course.CourseGroups.Select(cg => cg.GroupId).ToList();
                    effectiveGroupIds = courseGroupIds.Intersect(selectedGroupIds).ToList();
                    
                    if (!effectiveGroupIds.Any())
                    {
                        warnings.Add("Course is in scope but has no selected linked groups.");
                    }
                }
                else
                {
                    // No course groups = general to all selected groups.
                    effectiveGroupIds = selectedGroupIds.ToList();
                }

                if (!selectedGroupIds.Any())
                {
                    warnings.Add("No student groups selected for this scope.");
                }

                ProgramCoursePlanItem? matchedPlan = null;
                if (source == "ProgramCoursePlanItems")
                {
                    matchedPlan = exactPlanMatches.FirstOrDefault();
                }

                scopedOfferings.Add(new CourseOffering
                {
                    Course = course,
                    PlanItemId = matchedPlan?.Id,
                    StudyYear = matchedPlan?.StudyYear ?? course.StudyYear,
                    LectureHours = matchedPlan?.LectureHours ?? course.LectureHours,
                    TutorialHours = matchedPlan?.TutorialHours ?? course.TutorialHours,
                    PracticalHours = matchedPlan?.LabHours ?? course.LabHours,
                    TheoryRoomType = matchedPlan != null ? matchedPlan.RequiredRoomType : course.RequiredRoomType,
                    PracticalRoomType = matchedPlan != null ? matchedPlan.PracticalRoomType : course.PracticalRoomType,
                    EffectiveGroupIds = effectiveGroupIds
                });
                result.CourseSources[course.Id] = source;
                result.EffectiveGroupsByCourse[course.Id] = effectiveGroupIds;
            }

            // 4. Trace Item Generation
            // Trace if included OR if it has ANY relation to the program (so user knows why related courses were excluded)
            bool traceIt = isIncluded || programMatch;
            
            if (traceIt)
            {
                result.TraceItems.Add(new CourseScopeTraceItem
                {
                    CourseId = course.Id,
                    CourseCode = course.Code,
                    CourseName = course.NameEn,
                    Source = string.IsNullOrEmpty(source) ? "Excluded" : source,
                    ProgramMatch = programMatch,
                    YearMatch = yearMatch,
                    SemesterMatch = semesterMatch,
                    Active = active,
                    Included = isIncluded,
                    Reason = reason,
                    EffectiveGroupIds = effectiveGroupIds,
                    EffectiveGroupCount = effectiveGroupIds.Count,
                    Warnings = warnings
                });
            }
        }

        // Deduplicate just in case
        result.CourseOfferings = scopedOfferings
            .GroupBy(o => o.PlanItemId.HasValue ? $"plan_{o.PlanItemId.Value}" : $"course_{o.Course.Id}_{programId}_{studyYear}_{semesterId}")
            .Select(g => g.First())
            .OrderBy(o => o.Course.Code).ToList();
        result.CourseIds = result.CourseOfferings.Select(o => o.Course.Id).ToList();

        // Build Debug Summary
        var sb = new StringBuilder();
        sb.AppendLine("Course Scope Summary:");
        sb.AppendLine($"- ProgramId: {programId}");
        sb.AppendLine($"- Study Year: {studyYear}");
        sb.AppendLine($"- SemesterId: {semesterId}");
        sb.AppendLine($"- Selected Groups Count: {selectedGroupIds.Count}");
        sb.AppendLine($"- Scoped Courses Count: {result.CourseOfferings.Count}");
        sb.AppendLine("Source Breakdown:");
        sb.AppendLine($"- ProgramCoursePlanItems: {result.TotalOfficialPlanItems}");
        sb.AppendLine($"- Strict Legacy Fallback: {result.TotalStrictLegacyItems}");
        
        result.DebugSummary = sb.ToString();

        _logger.LogInformation("TimetableCourseScopeService computed scope: {Summary}", result.DebugSummary);

        return result;
    }
}
