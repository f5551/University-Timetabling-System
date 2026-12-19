using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace UniversityTimetablingSystem.Web.Services;

public interface ISchedulingReadinessService
{
    Task<SchedulingReadinessResult> CheckReadinessAsync(TimetableReadinessRequest request);
    Task<SchedulingReadinessResult> CheckReadinessForCreateAsync(CheckReadinessRequest request);
}

public class SchedulingReadinessService : ISchedulingReadinessService
{
    private readonly AppDbContext _db;
    private readonly ILogger<SchedulingReadinessService> _logger;
    private readonly ITimetableCourseScopeService _scopeService;

    public SchedulingReadinessService(AppDbContext db, ILogger<SchedulingReadinessService> logger, ITimetableCourseScopeService scopeService)
    {
        _db = db;
        _logger = logger;
        _scopeService = scopeService;
    }

    public async Task<SchedulingReadinessResult> CheckReadinessAsync(TimetableReadinessRequest request)
    {
        var groupIdsList = new List<int>();
        if (!string.IsNullOrWhiteSpace(request.SelectedGroupIds))
        {
            groupIdsList = request.SelectedGroupIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s, out var i) ? i : 0)
                .Where(i => i > 0).ToList();
        }

        var req = new CheckReadinessRequest {
            SemesterId = request.SemesterId ?? 0,
            ProgramId = request.ProgramId ?? 0,
            StudyYear = request.StudyYear,
            SelectedGroupIds = groupIdsList,
            AllowedDays = request.AllowedDays ?? new List<string>(),
            AllowedTimeSlotIds = request.AllowedTimeSlotIds ?? new List<int>(),
            AllowUnassignedInstructor = request.AllowUnassignedInstructor, 
            IncludeUnlinkedCoursesForAllProgramGroups = request.IncludeUnlinkedCoursesForAllProgramGroups,
            LabSplitPlanJson = request.LabSplitPlanJson,
            CheckCoursesWithoutLinkedGroups = request.CheckCoursesWithoutLinkedGroups,
            CheckCoursesWithoutInstructor = request.CheckCoursesWithoutInstructor,
            CheckZeroRequiredSessions = request.CheckZeroRequiredSessions,
            CheckRoomTypeCompatibility = request.CheckRoomTypeCompatibility,
            CheckGroupCapacityAgainstRooms = request.CheckGroupCapacityAgainstRooms,
            CheckEnoughAvailableSlots = request.CheckEnoughAvailableSlots,
            CheckInstructorAvailabilityConfigured = request.CheckInstructorAvailabilityConfigured,
            CheckTooFewSuitableRooms = request.CheckTooFewSuitableRooms,
            CheckStrictMaxHoursPerDay = request.CheckStrictMaxHoursPerDay,
            CheckLegacyFallbackPlanItems = request.CheckLegacyFallbackPlanItems,
            RespectInstructorAvailability = request.RespectInstructorAvailability
        };

        return await CheckReadinessForCreateAsync(req);
    }

    public async Task<SchedulingReadinessResult> CheckReadinessForCreateAsync(CheckReadinessRequest request)
    {
        _logger.LogInformation("Starting CheckReadinessForCreateAsync. SemesterId={SemesterId}, ProgramId={ProgramId}, HasLabSplitPlanJson={HasPlan}", request.SemesterId, request.ProgramId, !string.IsNullOrWhiteSpace(request.LabSplitPlanJson));
        
        var items = new List<SchedulingReadinessItem>();
        try 
        {
            var isAr = Helpers.L.Lang() == "ar";

            int semesterId = request.SemesterId;
            int programId = request.ProgramId;
            int? studyYear = request.StudyYear;
            var selectedGroupIds = request.SelectedGroupIds ?? new List<int>();
            var allowedDays = request.AllowedDays ?? new List<string>();
            var allowedTimeSlotIds = request.AllowedTimeSlotIds ?? new List<int>();

            // -------------------------------------------------------------
            // 1. Core Checks (Always ON)
            var semester = await _db.Semesters.AsNoTracking().FirstOrDefaultAsync(s => s.Id == semesterId);
            if (semester == null || !semester.IsActive) 
            {
                items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Invalid Semester"), Description = Helpers.L.T("A valid active semester must be selected.") });
            }
            else 
            {
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Semester Selected"), Description = Helpers.L.T("Semester configuration is valid."), SemesterName = semester.NameEn });
            }

            var program = await _db.Programs.AsNoTracking().FirstOrDefaultAsync(p => p.Id == programId);
            if (program == null || !program.IsActive) 
            {
                items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Invalid Program"), Description = Helpers.L.T("An active academic program must be selected.") });
            }
            else 
            {
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Program Selected"), Description = Helpers.L.T("Program configuration is valid."), ProgramName = program.NameEn });
            }

            if (allowedDays == null || !allowedDays.Any()) 
            {
                items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("No Study Days"), Description = Helpers.L.T("At least one study day must be selected.") });
            }
            else 
            {
                var daysItem = new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Study Days Selected"), Description = $"{allowedDays.Count} " + (isAr ? "أيام محددة" : "days selected") };
                daysItem.DetailItems.AddRange(allowedDays);
                items.Add(daysItem);
            }

            if (allowedTimeSlotIds == null || !allowedTimeSlotIds.Any()) 
            {
                items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("No Time Slots"), Description = Helpers.L.T("At least one time slot must be selected.") });
            }
            else 
            {
                var slots = await _db.TimeSlots.AsNoTracking().Where(t => allowedTimeSlotIds.Contains(t.Id)).OrderBy(t => t.StartTime).ToListAsync();
                var slotsItem = new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Time Slots Selected"), Description = $"{slots.Count} " + (isAr ? "فترات زمنية" : "time slots selected") };
                slotsItem.DetailItems.AddRange(slots.Select(s => $"{s.StartTime:hh\\:mm} - {s.EndTime:hh\\:mm}"));
                items.Add(slotsItem);
            }

            if (selectedGroupIds == null || !selectedGroupIds.Any()) 
            {
                items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("No Groups"), Description = Helpers.L.T("At least one student group must be selected.") });
            }
            else 
            {
                var groupsForDisplay = await _db.Groups.AsNoTracking().Where(g => selectedGroupIds.Contains(g.Id)).ToListAsync();
                var groupsItem = new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Groups Selected"), Description = $"{groupsForDisplay.Count} " + (isAr ? "مجموعة" : "groups selected") };
                groupsItem.DetailItems.AddRange(groupsForDisplay.Select(g => g.Code));
                items.Add(groupsItem);
            }

            // Removed early return: if (items.Any(i => i.Level == "Critical")) return FinalizeResult(items);

            // 2. Data Fetching
            var scopeResult = await _scopeService.GetScopedCoursesAsync(programId, studyYear ?? 0, semesterId, selectedGroupIds);
            var offerings = scopeResult.CourseOfferings;

            // Missing Course Guard
            var candidates = scopeResult.TraceItems.Where(t => t.ProgramMatch && t.YearMatch && t.SemesterMatch).ToList();
            var missingCourses = candidates.Where(t => !offerings.Any(o => o.Course.Id == t.CourseId)).ToList();
            
            if (missingCourses.Any())
            {
                var missingDesc = missingCourses.Select(t => $"{t.CourseCode} - {t.CourseName} - {t.Reason}");
                items.Add(new SchedulingReadinessItem
                {
                    Category = "Course Scope",
                    Level = "Critical",
                    Title = "Course Missing from Scope",
                    Description = "The following courses match the program, year, and semester but were excluded:\n" + string.Join("\n", missingDesc)
                });
            }

            // Count Mismatch Guard
            int expectedAuthorizedCourses = scopeResult.TotalOfficialPlanItems + scopeResult.TotalStrictLegacyItems;
            
            if (expectedAuthorizedCourses != offerings.Count)
            {
                var missingCoursesTrace = scopeResult.TraceItems.Where(t => t.Included == false && (t.ProgramMatch || t.Source != "Excluded")).Select(t => $"{t.CourseCode} - {t.CourseName} - {t.Reason}");
                
                string errorType = expectedAuthorizedCourses > offerings.Count ? "Under-selection" : "Over-selection";
                string desc = $"Course Scope {errorType} detected.\nExpected authorized courses: {expectedAuthorizedCourses}\nScoped courses: {offerings.Count}";
                if (missingCoursesTrace.Any())
                {
                    desc += $"\n\nMissing/Excluded Candidate Courses:\n" + string.Join("\n", missingCoursesTrace.Select(m => $"- {m}"));
                }
                
                items.Add(new SchedulingReadinessItem 
                { 
                    Level = "Critical", 
                    Category = "Course Scope", 
                    Title = $"Course Count Mismatch ({errorType})", 
                    Description = desc
                });
            }

            // Build detailed Scope Trace description
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Expected Authorized Courses: {expectedAuthorizedCourses}");
            sb.AppendLine($" - Official Plan Matches: {scopeResult.TotalOfficialPlanItems}");
            sb.AppendLine($" - Strict Legacy Matches: {scopeResult.TotalStrictLegacyItems}");
            sb.AppendLine($"Final Scoped Courses Count: {offerings.Count}");
            sb.AppendLine();
            sb.AppendLine("Course Details (Included & Filtered Candidates):");
            
            // Format as a simple markdown table-like structure for readability
            sb.AppendLine("CODE | SOURCE | MATCHES (P,Y,S) | ACTIVE | STATUS | GROUPS | WARNINGS / REASON");
            sb.AppendLine("--------------------------------------------------------------------------------");
            foreach(var t in scopeResult.TraceItems.OrderByDescending(x => x.Included).ThenBy(x => x.CourseCode))
            {
                string status = t.Included ? "INCLUDED" : "EXCLUDED";
                string matches = $"({(t.ProgramMatch?"Y":"N")},{(t.YearMatch?"Y":"N")},{(t.SemesterMatch?"Y":"N")})";
                string activeStr = t.Active ? "Y" : "N";
                string groupStr = t.Included ? t.EffectiveGroupCount.ToString() : "-";
                
                string warnReason = t.Included ? string.Join(", ", t.Warnings) : t.Reason;
                
                sb.AppendLine($"{t.CourseCode} | {t.Source} | {matches} | {activeStr} | {status} | {groupStr} | {warnReason}");
            }

            // Add Debug Summary to Readiness Items
            items.Add(new SchedulingReadinessItem { Level = "Ready", Category = "Scope Trace", Title = "Detailed Scope Trace", Description = sb.ToString() });

            var rooms = await _db.Rooms.AsNoTracking().Where(r => r.IsActive && r.Type != RoomType.OutOfService).ToListAsync();
            
            var groupsQuery = _db.Groups.AsNoTracking().Where(g => g.IsActive && g.ProgramId == programId);
            if (studyYear.HasValue && studyYear > 0) groupsQuery = groupsQuery.Where(g => g.Year == studyYear.Value);
            if (selectedGroupIds.Any()) groupsQuery = groupsQuery.Where(g => selectedGroupIds.Contains(g.Id));
            var groups = await groupsQuery.ToListAsync();

            var snapshots = await _db.TimetableGroupSnapshots.Where(s => s.TimetableId == request.TimetableId).ToDictionaryAsync(s => s.StudentGroupId, s => s.StudentCountAtGeneration);
            foreach (var g in groups)
            {
                if (snapshots.TryGetValue(g.Id, out var count))
                {
                    g.StudentsCount = count;
                }
            }

            var selectedGroupNames = groups.Select(g => g.Code).ToList();
            var allInstructors = await _db.Instructors.AsNoTracking().ToDictionaryAsync(i => i.Id);
            var instructorAvailabilities = await _db.InstructorAvailability.AsNoTracking().Select(a => a.InstructorId).Distinct().ToListAsync();

            if (!offerings.Any())
            {
                items.Add(new SchedulingReadinessItem { Level = "Warning", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("No Courses"), Description = Helpers.L.T("No active courses found for the selected program and semester.") });
            }
            else
            {
                var coursesItem = new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("Courses Available"), Description = $"{offerings.Count} " + (isAr ? "مادة فعالة" : "active courses") };
                coursesItem.DetailItems.AddRange(offerings.OrderBy(o => o.Course.Code).Take(5).Select(o => $"{o.Course.Code} - {o.Course.NameEn}"));
                if (offerings.Count > 5) coursesItem.DetailItems.Add($"and {offerings.Count - 5} more...");
                items.Add(coursesItem);
            }

            if (!rooms.Any())
            {
                items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("No Rooms"), Description = Helpers.L.T("There are no active rooms available to schedule sessions.") });
            }
            else
            {
                var roomsItem = new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("Rooms Available"), Description = $"{rooms.Count} " + (isAr ? "قاعات فعالة" : "active rooms") };
                roomsItem.Details[isAr ? "قاعات محاضرات" : "Lecture Halls"] = rooms.Count(r => r.Type == RoomType.LectureHall).ToString();
                roomsItem.Details[isAr ? "قاعات دروس" : "Tutorial Rooms"] = rooms.Count(r => r.Type == RoomType.TutorialRoom).ToString();
                roomsItem.Details[isAr ? "مختبرات" : "Labs"] = rooms.Count(r => r.Type == RoomType.Lab || r.Type == RoomType.ComputerLab || r.Type == RoomType.Studio).ToString();
                if (rooms.Any()) roomsItem.Details[isAr ? "نطاق السعة" : "Capacity Range"] = $"{rooms.Min(r => r.Capacity)} - {rooms.Max(r => r.Capacity)}";
                items.Add(roomsItem);
            }

            // 3. Course-level checks
            int availableGroupSlots = (allowedDays?.Count ?? 0) * (allowedTimeSlotIds?.Count ?? 0);
            var groupRequiredSessionsDict = groups.ToDictionary(g => g.Id, g => 0);

            int unlinkedGroupIssuesCount = 0;
            int noInstructorIssuesCount = 0;
            int zeroSessionsIssuesCount = 0;
            int roomTypeIssuesCount = 0;
            int instructorAvailIssuesCount = 0;
            int legacyFallbackIssuesCount = 0;
            int groupCapIssuesCount = 0;
            int availableSlotsIssuesCount = 0;

            if (request.CheckInstructorAvailabilityConfigured)
            {
                items.Add(new SchedulingReadinessItem
                {
                    Level = "Info", Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Instructor Availability"),
                    Description = request.RespectInstructorAvailability 
                        ? Helpers.L.T("Instructor Availability Check Enabled") 
                        : Helpers.L.T("Instructor Availability Check Disabled. Availability will be ignored during scheduling.")
                });
            }

            var activeTimeSlots = await _db.TimeSlots.AsNoTracking()
                .Where(t => allowedTimeSlotIds.Contains(t.Id))
                .OrderBy(t => t.StartTime)
                .ToListAsync();

            foreach (var o in offerings)
            {
                var course = o.Course;
                try
                {
                    int? cStudyYear = o.StudyYear ?? course.StudyYear;
                    string planSource = o.PlanItemId.HasValue ? "Program Course Plan" : "Legacy Global Course";
                    
                    if (request.CheckLegacyFallbackPlanItems && !o.PlanItemId.HasValue)
                    {
                        legacyFallbackIssuesCount++;
                        items.Add(new SchedulingReadinessItem
                        {
                            Level = "Warning", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Course Uses Legacy Setup"),
                            Description = Helpers.L.T("This course is falling back to global settings because it lacks a specific program course plan item. Update the course to define per-program load."),
                            CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                            ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear,
                            ActionText = Helpers.L.T("Go to Course Edit"), ActionUrl = $"/Courses/Edit/{course.Id}"
                        });
                    }

                    // Compute required sessions from Offering
                    var theorySessionsPerWeek = (o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0;
                    var pracSessionsPerWeek = o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0;
                    int courseSessions = theorySessionsPerWeek + pracSessionsPerWeek;

                    if (request.CheckZeroRequiredSessions && courseSessions == 0)
                    {
                        zeroSessionsIssuesCount++;
                        items.Add(new SchedulingReadinessItem
                        {
                            Level = "Warning", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("Course requires zero sessions"),
                            Description = Helpers.L.T("This course requires zero sessions per week based on its configured load. It will not be scheduled."),
                            ActionText = Helpers.L.T("Go to Course Edit"), ActionUrl = $"/Courses/Edit/{course.Id}",
                            CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                            ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                        });
                    }

                    if ((o.LectureHours + o.TutorialHours) == 3)
                    {
                        bool hasConsecutivePair = false;
                        for (int i = 0; i < activeTimeSlots.Count - 1; i++)
                        {
                            if (activeTimeSlots[i].EndTime == activeTimeSlots[i+1].StartTime)
                            {
                                hasConsecutivePair = true;
                                break;
                            }
                        }

                        if (!hasConsecutivePair)
                        {
                            items.Add(new SchedulingReadinessItem
                            {
                                Level = "Critical", Category = Helpers.L.T("Time Slots"), Title = Helpers.L.T("No Consecutive Time Slots"),
                                Description = Helpers.L.T("3-hour theory courses require consecutive time slots, but no consecutive slot pair is available."),
                                CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                            });
                        }
                    }

                    var courseGroupIds = o.EffectiveGroupIds;
                    var courseGroups = groups.Where(g => courseGroupIds.Contains(g.Id)).ToList();
                    
                    if (request.CheckCoursesWithoutLinkedGroups && !courseGroupIds.Any())
                    {
                        unlinkedGroupIssuesCount++;
                        var issue = new SchedulingReadinessItem
                        {
                            Level = "Warning", Category = Helpers.L.T("Unlinked Courses"), Title = Helpers.L.T("Course has no linked groups"),
                            Description = Helpers.L.T("This course is in scope but is not linked to any of the selected student groups. It will not be scheduled for them."),
                            ActionText = Helpers.L.T("Go to Course Edit"), ActionUrl = $"/Courses/Edit/{course.Id}",
                            CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                            ProgramName = program?.NameEn, SemesterName = semester?.NameEn,
                            StudyYear = cStudyYear, PlanSource = planSource,
                            SelectedGroups = selectedGroupNames.ToList()
                        };
                        items.Add(issue);
                    }

                    foreach(var g in courseGroups)
                    {
                        if (groupRequiredSessionsDict.ContainsKey(g.Id))
                            groupRequiredSessionsDict[g.Id] += courseSessions;
                    }

                    // Instructor checks
                    var hasTheory = (o.LectureHours + o.TutorialHours) > 0;
                    var hasPractical = o.PracticalHours > 0;
                    var theoryInsts = course.CourseInstructors?.Where(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory || ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Tutorial).Select(ci => ci.InstructorId).ToList() ?? new List<int>();
                    var practicalInsts = course.CourseInstructors?.Where(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical).Select(ci => ci.InstructorId).ToList() ?? new List<int>();
                    var missingTheoryInst = hasTheory && !theoryInsts.Any();
                    var missingPracticalInst = hasPractical && !practicalInsts.Any();

                    if (request.CheckCoursesWithoutInstructor && (missingTheoryInst || missingPracticalInst))
                    {
                        noInstructorIssuesCount++;
                        var instIssue = new SchedulingReadinessItem
                        {
                            Level = request.AllowUnassignedInstructor ? "Warning" : "Critical", 
                            Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Course has no official instructor"),
                            Description = Helpers.L.T("Course does not have an official instructor assigned."), 
                            ActionText = Helpers.L.T("Go to Course Edit"), ActionUrl = $"/Courses/Edit/{course.Id}",
                            CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                            ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                        };
                        instIssue.Details["AssignedInstructorId"] = "Missing";
                        instIssue.Details["CourseInstructors Count"] = course.CourseInstructors.Count.ToString();
                        instIssue.Details[isAr ? "الحل المقترح" : "Suggested Fix"] = isAr ? "اختر مدرس للمادة" : "Assign instructor to this course";
                        items.Add(instIssue);
                    }
                    else if (request.CheckCoursesWithoutInstructor)
                    {
                        var invalidInsts = new List<int>();
                        foreach (var instId in theoryInsts.Concat(practicalInsts))
                        {
                            if (!allInstructors.ContainsKey(instId) || !allInstructors[instId].IsActive)
                                invalidInsts.Add(instId);
                        }
                        if (invalidInsts.Any())
                        {
                            noInstructorIssuesCount++;
                            var instIssue = new SchedulingReadinessItem
                            {
                                Level = "Critical", Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Assigned instructor is invalid or inactive"),
                                Description = Helpers.L.T("The assigned instructor is either deleted or inactive."),
                                ActionText = Helpers.L.T("Go to Course Edit"), ActionUrl = $"/Courses/Edit/{course.Id}",
                                CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                            };
                            items.Add(instIssue);
                        }
                    }

                    if (request.CheckInstructorAvailabilityConfigured)
                    {
                        var instsToCheck = new List<int>();
                        if (hasTheory) instsToCheck.AddRange(theoryInsts);
                        if (hasPractical) instsToCheck.AddRange(practicalInsts);

                        foreach (var instId in instsToCheck.Distinct())
                        {
                            if (allInstructors.ContainsKey(instId) && !instructorAvailabilities.Contains(instId))
                            {
                                if (request.RespectInstructorAvailability)
                                {
                                    instructorAvailIssuesCount++;
                                    items.Add(new SchedulingReadinessItem
                                    {
                                        Level = "Warning", Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Instructor Availability Not Configured"),
                                        Description = Helpers.L.T("Instructor has no defined availability slots. This may prevent some sessions from being scheduled since Respect Instructor Availability is enabled."),
                                        CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                        InstructorName = allInstructors[instId].NameEn,
                                        ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource,
                                        ActionText = Helpers.L.T("View Instructor"), ActionUrl = $"/Instructors/Details/{instId}"
                                    });
                                }
                                else
                                {
                                    items.Add(new SchedulingReadinessItem
                                    {
                                        Level = "Info", Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Instructor Availability Not Configured"),
                                        Description = Helpers.L.T("Instructor availability is not configured, but it will be ignored because Respect Instructor Availability is disabled."),
                                        CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                        InstructorName = allInstructors[instId].NameEn,
                                        ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                                    });
                                }
                            }
                        }
                    }

                    // Room Type Checks
                    if (request.CheckRoomTypeCompatibility)
                    {
                        if (o.PracticalHours > 0 && o.PracticalRoomType == null)
                        {
                            roomTypeIssuesCount++;
                            items.Add(new SchedulingReadinessItem
                            {
                                Level = "Warning", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("Practical course missing Room Type"),
                                Description = Helpers.L.T("Practical course has no Practical Room Type specified."),
                                ActionText = Helpers.L.T("Go to Course"), ActionUrl = $"/Courses/Edit/{course.Id}",
                                CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                            });
                        }
                        if ((o.LectureHours + o.TutorialHours) > 0 && o.TheoryRoomType == null)
                        {
                            roomTypeIssuesCount++;
                            items.Add(new SchedulingReadinessItem
                            {
                                Level = "Warning", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("Theory course missing Room Type"),
                                Description = Helpers.L.T("Theory course has no Theory Room Type specified."),
                                ActionText = Helpers.L.T("Go to Course"), ActionUrl = $"/Courses/Edit/{course.Id}",
                                CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                            });
                        }
                        if (o.TheoryRoomType != null && !rooms.Any(r => UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.IsCompatibleRoomType(o.TheoryRoomType.Value, r.Type)))
                        {
                            roomTypeIssuesCount++;
                            var rtIssue = new SchedulingReadinessItem
                            {
                                Level = "Critical", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("Required Theory Room Type unavailable"),
                                Description = Helpers.L.T("Theory sessions require a room type that is not available."),
                                ActionText = Helpers.L.T("Go to Rooms"), ActionUrl = "/Rooms",
                                CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                            };
                            rtIssue.Details["Required Type"] = o.TheoryRoomType.ToString() ?? "";
                            items.Add(rtIssue);
                        }
                        if (o.PracticalRoomType != null && !rooms.Any(r => UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.IsCompatibleRoomType(o.PracticalRoomType.Value, r.Type)))
                        {
                            roomTypeIssuesCount++;
                            var rtIssue = new SchedulingReadinessItem
                            {
                                Level = "Critical", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("Required Practical Room Type unavailable"),
                                Description = Helpers.L.T("Practical sessions require a room type that is not available."),
                                ActionText = Helpers.L.T("Go to Rooms"), ActionUrl = "/Rooms",
                                CourseCode = course.Code, CourseName = course.NameEn, CourseId = course.Id,
                                ProgramName = program?.NameEn, SemesterName = semester?.NameEn, StudyYear = cStudyYear, PlanSource = planSource
                            };
                            rtIssue.Details["Required Type"] = o.PracticalRoomType.ToString() ?? "";
                            items.Add(rtIssue);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Course-level check failed for course {CourseId}", course.Id);
                    items.Add(new SchedulingReadinessItem
                    {
                        Level = "Critical", Category = Helpers.L.T("System Error"), Title = $"{Helpers.L.T("Validation Error")}: Course Checks",
                        Description = $"Error processing course {course.Code}: {ex.Message}"
                    });
                }
            }

            int tooFewRoomsIssuesCount = 0;
            if (request.CheckTooFewSuitableRooms)
            {
                try
                {
                    var reqTypes = offerings.Select(o => o.TheoryRoomType).Concat(offerings.Select(o => o.PracticalRoomType)).Where(t => t != null).Distinct().Select(t => t.Value).ToList();
                    foreach (var type in reqTypes)
                    {
                        int count = rooms.Count(r => UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.IsCompatibleRoomType(type, r.Type));
                        if (count <= 1 && offerings.Count(o => o.TheoryRoomType == type || o.PracticalRoomType == type) > 3)
                        {
                            items.Add(new SchedulingReadinessItem
                            {
                                Level = "Warning", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("Too Few Suitable Rooms"),
                                Description = $"Very few rooms ({count}) available for required room type {type}."
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Too Few Rooms check failed");
                    items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("System Error"), Title = $"{Helpers.L.T("Validation Error")}: Too Few Rooms", Description = ex.Message });
                }
            }

            int strictMaxHoursIssuesCount = 0;
            if (request.CheckStrictMaxHoursPerDay && request.MaxHoursPerGroupPerDay.HasValue && request.MaxHoursPerGroupPerDay.Value > 0 && request.MaxHoursPerGroupPerDay.Value < 4)
            {
                items.Add(new SchedulingReadinessItem
                {
                    Level = "Warning", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Strict Max Hours Per Day"),
                    Description = Helpers.L.T("Max hours per day is set very low. This may cause scheduling failures.")
                });
            }

            // Group capacity checks
            if (availableGroupSlots > 0 && request.CheckEnoughAvailableSlots)
            {
                try
                {
                    foreach (var group in groups)
                    {
                        int requiredSessions = groupRequiredSessionsDict[group.Id];
                        if (requiredSessions > availableGroupSlots)
                        {
                            var groupIssue = new SchedulingReadinessItem
                            {
                                Level = "Warning", Category = Helpers.L.T("Group Capacity"), Title = Helpers.L.T("Not Enough Available Slots For Required Sessions"),
                                Description = $"Student group {group.Code} requires {requiredSessions} sessions, but only {availableGroupSlots} slots are available."
                            };
                            groupIssue.Details["Group Name"] = group.Code;
                            groupIssue.Details["Required Sessions"] = requiredSessions.ToString();
                            groupIssue.Details["Available Slots"] = availableGroupSlots.ToString();
                            groupIssue.Details["Difference"] = (requiredSessions - availableGroupSlots).ToString();
                            items.Add(groupIssue);
                        }
                        else if (requiredSessions >= availableGroupSlots * 0.9)
                        {
                            var groupIssue = new SchedulingReadinessItem
                            {
                                Level = "Warning", Category = Helpers.L.T("Group Capacity"), Title = Helpers.L.T("Group Near Capacity"),
                                Description = $"Student group {group.Code} requires {requiredSessions} sessions out of {availableGroupSlots} slots."
                            };
                            groupIssue.Details["Group Name"] = group.Code;
                            items.Add(groupIssue);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Group Capacity check failed");
                    items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("System Error"), Title = $"{Helpers.L.T("Validation Error")}: Group Capacity", Description = ex.Message });
                }
            }

            // Room size checks
            if (request.CheckGroupCapacityAgainstRooms && rooms.Any() && groups.Any())
            {
                try
                {
                    int maxRoomCap = rooms.Max(r => r.Capacity);
                    var oversizedGroups = groups.Where(g => g.StudentsCount > maxRoomCap).ToList();
                    foreach (var og in oversizedGroups)
                    {
                        groupCapIssuesCount++;
                        var capIssue = new SchedulingReadinessItem
                        {
                            Level = "Critical", Category = Helpers.L.T("Capacity"), Title = Helpers.L.T("Group Capacity Exceeds Available Rooms"),
                            Description = $"Group {og.Code} has more students ({og.StudentsCount}) than the largest available room ({maxRoomCap}).", 
                            ActionText = Helpers.L.T("Go to Rooms"), ActionUrl = "/Rooms"
                        };
                        capIssue.Details["Group Name"] = og.Code;
                        capIssue.Details["Group Size"] = og.StudentsCount.ToString();
                        capIssue.Details["Max Room Capacity"] = maxRoomCap.ToString();
                        capIssue.Details["Difference"] = (og.StudentsCount - maxRoomCap).ToString();
                        items.Add(capIssue);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Room size check failed");
                    items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("System Error"), Title = $"{Helpers.L.T("Validation Error")}: Room Size", Description = ex.Message });
                }
            }

            // Load Estimate by Room Type and Global Room Guard
            int daysCount = allowedDays?.Count > 0 ? allowedDays.Count : 6;
            int slotsCount = allowedTimeSlotIds?.Count > 0 ? allowedTimeSlotIds.Count : await _db.TimeSlots.CountAsync(s => s.IsActive);
            
            var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
            
            var reservedEntries = await _db.ScheduleEntries
                .Where(e => e.Timetable != null && 
                            e.Timetable.SemesterId == request.SemesterId && 
                            resourceHoldingStatuses.Contains(e.Timetable.Status))
                .Select(e => new { e.RoomId, e.Day, e.TimeSlotId })
                .Distinct()
                .ToListAsync();

            var globallyReservedSlotsByRoom = reservedEntries
                .GroupBy(e => e.RoomId)
                .ToDictionary(g => g.Key, g => g.Count());

            var requiredTypes = offerings.Select(o => o.TheoryRoomType)
                .Concat(offerings.Select(o => o.PracticalRoomType))
                .Where(t => t != null)
                .Select(t => t.Value)
                .Distinct()
                .ToList();
            
            if (request.CheckEnoughAvailableSlots)
            {
                try
                {
                    foreach (var type in requiredTypes)
                    {
                        var typeRooms = rooms.Where(r => UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.IsCompatibleRoomType(type, r.Type)).ToList();
                        int typeTotalCapacity = 0;
                        foreach (var r in typeRooms)
                        {
                            int totalRoomSlots = daysCount * slotsCount;
                            int reservedSlots = globallyReservedSlotsByRoom.ContainsKey(r.Id) ? globallyReservedSlotsByRoom[r.Id] : 0;
                            typeTotalCapacity += Math.Max(0, totalRoomSlots - reservedSlots);
                        }

                        int typeRequiredSessions = 0;
                        foreach (var o in offerings)
                        {
                            var pracSessionsPerWeek = o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0;
                            var theorySessionsPerWeek = (o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0;
                            
                            if (o.PracticalRoomType == type) typeRequiredSessions += pracSessionsPerWeek * selectedGroupIds.Count;
                            if (o.TheoryRoomType == type && type != RoomType.Lab)
                                typeRequiredSessions += theorySessionsPerWeek * selectedGroupIds.Count;
                        }

                        if (typeRequiredSessions > typeTotalCapacity)
                        {
                            items.Add(new SchedulingReadinessItem
                            {
                                Level = "Critical", Category = Helpers.L.T("Capacity"), Title = Helpers.L.T("Potential scheduling overflow"),
                                Description = $"لا توجد سعة كافية في القاعات المتاحة (نوع {type}). السعة المتوفرة: {typeTotalCapacity}، المطلوبة: {typeRequiredSessions}. أضف قاعات، أو زد الأيام/الفترات، أو ألغِ/أرشف جداول قديمة لتحرير الموارد."
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Resource overflow check failed");
                    items.Add(new SchedulingReadinessItem { Level = "Critical", Category = Helpers.L.T("System Error"), Title = $"{Helpers.L.T("Validation Error")}: Resource Overflow", Description = ex.Message });
                }
            }

            if (request.CheckLegacyFallbackPlanItems && legacyFallbackIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("Legacy/Fallback Plan Source"), Description = Helpers.L.T("All scoped courses map correctly to program course plan items.") });
                
            if (request.CheckZeroRequiredSessions && zeroSessionsIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Courses"), Title = Helpers.L.T("Course with zero required sessions"), Description = Helpers.L.T("All scoped courses require at least one session.") });
                
            if (request.CheckCoursesWithoutLinkedGroups && unlinkedGroupIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Unlinked Courses"), Title = Helpers.L.T("Course has no linked groups"), Description = Helpers.L.T("All scoped courses are linked to selected student groups.") });
                
            if (request.CheckCoursesWithoutInstructor && noInstructorIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Course has no official instructor"), Description = Helpers.L.T("All scoped courses have valid instructor assignments.") });
                
            if (request.CheckInstructorAvailabilityConfigured && instructorAvailIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Instructors"), Title = Helpers.L.T("Instructor Availability Not Configured"), Description = Helpers.L.T("All assigned instructors have availability configured.") });
                
            if (request.CheckRoomTypeCompatibility && roomTypeIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("Room Type Compatibility"), Description = Helpers.L.T("All course required room types are available in selected rooms.") });
                
            if (request.CheckTooFewSuitableRooms && tooFewRoomsIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Rooms"), Title = Helpers.L.T("Too Few Suitable Rooms"), Description = Helpers.L.T("Sufficient rooms exist for all required room types.") });
                
            if (request.CheckStrictMaxHoursPerDay && strictMaxHoursIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Configuration"), Title = Helpers.L.T("Strict Max Hours Per Day"), Description = Helpers.L.T("Max hours per day is configured reasonably.") });
                
            if (request.CheckEnoughAvailableSlots && availableSlotsIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Group Capacity"), Title = Helpers.L.T("Enough Available Slots"), Description = Helpers.L.T("Available slots are sufficient for all required sessions.") });
                
            if (request.CheckGroupCapacityAgainstRooms && groupCapIssuesCount == 0)
                items.Add(new SchedulingReadinessItem { Level = "Ready", Category = Helpers.L.T("Capacity"), Title = Helpers.L.T("Group Capacity Exceeds Available Rooms"), Description = Helpers.L.T("All groups fit within the largest available room.") });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An unexpected error occurred during CheckReadinessForCreateAsync");
            items.Add(new SchedulingReadinessItem 
            { 
                Level = "Critical", 
                Category = Helpers.L.T("System Error"), 
                Title = Helpers.L.T("Unexpected Validation Error"), 
                Description = $"A critical error occurred while validating readiness: {ex.Message}" 
            });
        }

        return FinalizeResult(items);
    }

    private SchedulingReadinessResult FinalizeResult(List<SchedulingReadinessItem> items)
    {
        var result = new SchedulingReadinessResult();
        result.CriticalCount = items.Count(i => i.Level == "Critical");
        result.WarningCount = items.Count(i => i.Level == "Warning");
        result.ReadyCount = items.Count(i => i.Level == "Ready");
        
        result.IsReady = result.CriticalCount == 0;
        result.CanGenerate = result.CriticalCount == 0;
        result.Items = items;
        return result;
    }
}
