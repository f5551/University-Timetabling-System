using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Services
{
    public class TimetableCoursePreviewService : ITimetableCoursePreviewService
    {
        private readonly AppDbContext _db;
        private readonly ITimetableCourseScopeService _scopeService;

        public TimetableCoursePreviewService(AppDbContext db, ITimetableCourseScopeService scopeService)
        {
            _db = db;
            _scopeService = scopeService;
        }

        public async Task<CourseLoadPreviewResponse> GetCourseLoadPreviewAsync(int programId, int studyYear, int semesterId, List<int> selectedGroupIds)
        {
            var response = new CourseLoadPreviewResponse();

            if (programId <= 0 || studyYear <= 0 || semesterId <= 0)
                return response;

            selectedGroupIds ??= new List<int>();
            
            // Centralized Course Scope Fetching
            var scopeResult = await _scopeService.GetScopedCoursesAsync(programId, studyYear, semesterId, selectedGroupIds);
            var offerings = scopeResult.CourseOfferings;

            if (!offerings.Any() && !scopeResult.TraceItems.Any())
                return response;

            response.RequestProgramId = programId;
            response.RequestStudyYear = studyYear;
            response.RequestSemesterId = semesterId;
            response.RequestSelectedGroupIds = selectedGroupIds.ToList();
            response.ScopeTrace = scopeResult.TraceItems.Select(t => new CourseScopeTraceItemDto
            {
                CourseId = t.CourseId,
                CourseCode = t.CourseCode,
                CourseName = t.CourseName,
                Source = t.Source,
                ProgramMatch = t.ProgramMatch,
                YearMatch = t.YearMatch,
                SemesterMatch = t.SemesterMatch,
                Active = t.Active,
                Included = t.Included,
                Reason = t.Reason,
                EffectiveGroupCount = t.EffectiveGroupCount,
                EffectiveGroupIds = t.EffectiveGroupIds,
                Warnings = t.Warnings
            }).ToList();

            response.TotalCourses = offerings.Count;
            response.TheoryCourses = offerings.Count(o => o.Course.Type == CourseType.Theory || o.Course.Type == CourseType.Both);
            response.PracticalCourses = offerings.Count(o => o.Course.Type == CourseType.Practical || o.Course.Type == CourseType.Both);

            var courseIds = offerings.Select(o => o.Course.Id).ToList();

            var groupsCount = selectedGroupIds.Count;
            response.TotalGroups = groupsCount;

            var subgroups = await _db.TimetableLabSubgroups.AsNoTracking()
                .Where(s => selectedGroupIds.Contains(s.OriginalStudentGroupId))
                .ToListAsync();

            foreach (var o in offerings)
            {
                var c = o.Course;
                var item = new CoursePreviewItem
                {
                    CourseId = c.Id,
                    Code = c.Code,
                    NameEn = c.NameEn,
                    NameAr = c.NameAr,
                    Type = c.Type.ToString(),
                    Hours = $"{o.LectureHours} / {o.TutorialHours} / {o.PracticalHours}",
                    TheoryHours = o.LectureHours,
                    PracticalHours = o.PracticalHours,
                    TheoryRoomType = o.TheoryRoomType?.ToString(),
                    PracticalRoomType = o.PracticalRoomType?.ToString(),
                    Status = "Ready"
                };

                // Link Groups from Scope Result
                if (scopeResult.EffectiveGroupsByCourse.TryGetValue(c.Id, out var effectiveGroups))
                {
                    item.LinkedGroupsCount = effectiveGroups.Count;
                }
                else
                {
                    item.LinkedGroupsCount = 0;
                }

                // Append any scope warnings (e.g. missing groups)
                var traceItem = scopeResult.TraceItems.FirstOrDefault(t => t.CourseId == c.Id);
                if (traceItem != null && traceItem.Warnings.Any())
                {
                    item.Warnings.AddRange(traceItem.Warnings);
                }

                // Instructors
                item.TheoryInstructorsCount = c.CourseInstructors.Count(ci => ci.SessionType == InstructorSessionType.Theory);
                item.PracticalInstructorsCount = c.CourseInstructors.Count(ci => ci.SessionType == InstructorSessionType.Practical);

                // Expected Sessions Calculations
                if (c.Type == CourseType.Theory || c.Type == CourseType.Both)
                {
                    var theorySessionsPerWeek = (o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0;
                    item.ExpectedTheorySessions = theorySessionsPerWeek * item.LinkedGroupsCount;
                    response.TheorySessions += item.ExpectedTheorySessions;
                }

                if (c.Type == CourseType.Practical || c.Type == CourseType.Both)
                {
                    int cPracticalSessions = 0;
                    var pracSessionsPerWeek = o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0;
                    if (subgroups.Any())
                    {
                        var relevantSubgroups = subgroups.Where(s => item.LinkedGroupsCount > 0 && selectedGroupIds.Contains(s.OriginalStudentGroupId)).ToList();
                        cPracticalSessions = pracSessionsPerWeek * relevantSubgroups.Count();
                        response.ExpectedLabSubgroups += relevantSubgroups.Count();
                    }
                    else
                    {
                        cPracticalSessions = pracSessionsPerWeek * item.LinkedGroupsCount;
                    }

                    item.ExpectedPracticalSessions = cPracticalSessions;
                    response.PracticalSessions += item.ExpectedPracticalSessions;
                }

                // Check Warnings
                if (item.ExpectedTheorySessions > 0 && item.TheoryInstructorsCount == 0)
                    item.Warnings.Add("Missing Theory Instructor");
                if (item.ExpectedPracticalSessions > 0 && item.PracticalInstructorsCount == 0)
                    item.Warnings.Add("Missing Practical Instructor");
                if (item.LinkedGroupsCount == 0 && !item.Warnings.Contains("No selected groups are linked to this course."))
                    item.Warnings.Add("Unlinked Groups");
                if (c.Type == CourseType.Theory || c.Type == CourseType.Both)
                {
                    if (string.IsNullOrEmpty(item.TheoryRoomType))
                        item.Warnings.Add("Missing Theory Room Type");
                }
                if (c.Type == CourseType.Practical || c.Type == CourseType.Both)
                {
                    if (string.IsNullOrEmpty(item.PracticalRoomType))
                        item.Warnings.Add("Missing Practical Room Type");
                }

                if (item.Warnings.Any())
                    item.Status = "Warning";

                response.Courses.Add(item);
            }

            response.TotalExpectedSessions = response.TheorySessions + response.PracticalSessions;
            response.Courses = response.Courses.OrderBy(c => c.Code).ToList();

            return response;
        }
    }
}