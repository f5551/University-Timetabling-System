using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Text;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.SchedulingEngine;
using UniversityTimetablingSystem.Web.ViewModels;
using UniversityTimetablingSystem.Web.Helpers;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class TimetablesController : Controller
{
    private readonly AppDbContext _db;
    private readonly Scheduler _scheduler;
    private readonly IActivityLogService _audit;
    private readonly ILogger<TimetablesController> _logger;
    private readonly UniversityTimetablingSystem.Web.Services.IManualEditValidationService _manualValidationService;
    private readonly ITimetableActivityService _actSvc;
    private readonly UniversityTimetablingSystem.Web.Services.ITimetableCourseScopeService _scopeService;
    private readonly ITimetableDeletionService _deletionService;
    private static readonly DayOfWeekEnum[] WorkingDays =
        { DayOfWeekEnum.Saturday, DayOfWeekEnum.Sunday, DayOfWeekEnum.Monday, DayOfWeekEnum.Tuesday, DayOfWeekEnum.Wednesday, DayOfWeekEnum.Thursday };

    public TimetablesController(AppDbContext db, Scheduler scheduler, IActivityLogService audit, ILogger<TimetablesController> logger, UniversityTimetablingSystem.Web.Services.IManualEditValidationService manualValidationService, ITimetableActivityService actSvc, UniversityTimetablingSystem.Web.Services.ITimetableCourseScopeService scopeService, ITimetableDeletionService deletionService) 
    { 
        _db = db; _scheduler = scheduler; _audit = audit; _logger = logger; _manualValidationService = manualValidationService; _actSvc = actSvc; _scopeService = scopeService; _deletionService = deletionService;
    }

    // -------------------- INDEX --------------------
    public async Task<IActionResult> Index(string? q, int? semesterId, int? programId, int? studyYear, string? status, bool? hasConflicts, bool? hasUnscheduled, bool onlyConflicts = false)
    {
        var semesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.NameEn).ToListAsync();
        var query = _db.Timetables.Include(t => t.Semester).Include(t => t.Program).AsNoTracking().AsQueryable();

        if (onlyConflicts)
        {
            hasConflicts = true;
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var qString = q.Trim().ToLower();
            query = query.Where(t => t.Name.ToLower().Contains(qString) ||
                                     (t.Program != null && (t.Program.NameEn.ToLower().Contains(qString) || t.Program.NameAr.ToLower().Contains(qString))) ||
                                     (t.Semester != null && (t.Semester.NameEn.ToLower().Contains(qString) || t.Semester.NameAr.ToLower().Contains(qString))) ||
                                     (t.Notes != null && t.Notes.ToLower().Contains(qString)) ||
                                     t.Entries.Any(e => 
                                         e.Course.Code.ToLower().Contains(qString) ||
                                         e.Course.NameEn.ToLower().Contains(qString) ||
                                         e.Course.NameAr.ToLower().Contains(qString) ||
                                         (e.Instructor != null && (e.Instructor.NameEn.ToLower().Contains(qString) || e.Instructor.NameAr.ToLower().Contains(qString) || e.Instructor.Code.ToLower().Contains(qString)))
                                     ));
        }
        if (semesterId.HasValue && semesterId > 0)
            query = query.Where(t => t.SemesterId == semesterId);
        if (programId.HasValue && programId > 0)
            query = query.Where(t => t.ProgramId == programId);
        if (studyYear.HasValue && studyYear > 0)
            query = query.Where(t => t.StudyYear == studyYear);

        var raw = await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
        var ids = raw.Select(t => t.Id).ToList();
        
        var matchSummariesDict = new Dictionary<int, List<string>>();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var qString = q.Trim().ToLower();
            var matchedEntries = await _db.ScheduleEntries.AsNoTracking()
                .Include(e => e.Course)
                .Include(e => e.Instructor)
                .Where(e => ids.Contains(e.TimetableId) && 
                            (e.Course.Code.ToLower().Contains(qString) ||
                             e.Course.NameEn.ToLower().Contains(qString) ||
                             e.Course.NameAr.ToLower().Contains(qString) ||
                             (e.Instructor != null && (e.Instructor.NameEn.ToLower().Contains(qString) || e.Instructor.NameAr.ToLower().Contains(qString) || e.Instructor.Code.ToLower().Contains(qString)))))
                .ToListAsync();

            foreach (var group in matchedEntries.GroupBy(e => e.TimetableId))
            {
                var summaries = new List<string>();
                var matchedCourses = group.Where(e => e.Course.Code.ToLower().Contains(qString) || e.Course.NameEn.ToLower().Contains(qString) || e.Course.NameAr.ToLower().Contains(qString))
                                          .Select(e => $"Course: {e.Course.Code} - {(e.Course.NameEn.ToLower().Contains(qString) ? e.Course.NameEn : e.Course.NameAr)}").Distinct().ToList();
                var matchedInstructors = group.Where(e => e.Instructor != null && (e.Instructor.NameEn.ToLower().Contains(qString) || e.Instructor.NameAr.ToLower().Contains(qString) || e.Instructor.Code.ToLower().Contains(qString)))
                                              .Select(e => $"Instructor: {(e.Instructor!.NameEn.ToLower().Contains(qString) ? e.Instructor.NameEn : e.Instructor.NameAr)}").Distinct().ToList();
                
                summaries.AddRange(matchedCourses);
                summaries.AddRange(matchedInstructors);
                matchSummariesDict[group.Key] = summaries.Distinct().ToList();
            }
        }

        var entryStats = await _db.ScheduleEntries.AsNoTracking()
            .Where(e => ids.Contains(e.TimetableId))
            .GroupBy(e => e.TimetableId)
            .Select(g => new { Id = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Id);

        var conflictStats = await _db.ScheduleConflicts.AsNoTracking()
            .Where(c => ids.Contains(c.TimetableId))
            .GroupBy(c => c.TimetableId)
            .Select(g => new { 
                Id = g.Key, 
                Total = g.Count(), 
                Critical = g.Count(c => c.Severity == "Critical"), 
                Warning = g.Count(c => c.Severity == "Warning") 
            })
            .ToDictionaryAsync(x => x.Id);
        var latestRunList = await _db.GenerationRuns.AsNoTracking()
            .Where(r => ids.Contains(r.TimetableId) && r.CompletedAt != null)
            .OrderByDescending(r => r.StartedAt)
            .ToListAsync();
        var latestRuns = latestRunList
            .GroupBy(r => r.TimetableId)
            .ToDictionary(g => g.Key, g => g.First());

        // Phase 3: Fetch active approval requests for these timetables
        var approvalRequestList = await _db.TimetableApprovalRequests
            .Include(r => r.Decisions)
                .ThenInclude(d => d.ApproverUser)
            .Where(r => r.IsActive && ids.Contains(r.TimetableId))
            .OrderByDescending(r => r.SubmissionNumber)
            .ToListAsync();
        var approvalRequests = approvalRequestList
            .GroupBy(r => r.TimetableId)
            .ToDictionary(g => g.Key, g => g.First());

        var items = new List<TimetableListItemVm>();
        foreach (var t in raw)
        {
            var stats = entryStats.GetValueOrDefault(t.Id);
            var required = await ComputeRequiredAsync(t.SemesterId, t.ProgramId);
            var scheduled = stats?.Total ?? 0;
            var latestRun = latestRuns.GetValueOrDefault(t.Id);
            if (latestRun != null)
            {
                required = latestRun.TotalRequiredSessions;
                scheduled = latestRun.TotalScheduledSessions;
            }
            var unscheduled = latestRun?.TotalUnscheduledSessions ?? Math.Max(0, required - scheduled);
            var pct = required == 0 ? 0 : (int)Math.Round(scheduled * 100.0 / required);
            if (pct > 100) pct = 100;

            var cStats = conflictStats.GetValueOrDefault(t.Id);
            var totalConflicts = cStats?.Total ?? 0;
            var critConflicts = cStats?.Critical ?? 0;
            var warnConflicts = cStats?.Warning ?? 0;
            items.Add(new TimetableListItemVm
            {
                Id = t.Id, Name = t.Name, SemesterName = t.Semester?.NameEn,
                ProgramId = t.ProgramId, ProgramName = t.Program?.NameEn,
                Status = t.Status, HasEntries = scheduled > 0,
                CreatedAt = t.CreatedAt, UpdatedAt = t.CreatedAt,
                CompletionPercentage = pct,
                ScheduledSessionsCount = scheduled,
                UnscheduledSessionsCount = unscheduled,
                ConflictsCount = totalConflicts,
                CriticalConflictsCount = critConflicts,
                WarningConflictsCount = warnConflicts,
                ApprovalMatrix = approvalRequests.GetValueOrDefault(t.Id)?.Decisions.ToList() ?? new List<UniversityTimetablingSystem.Domain.Entities.TimetableApprovalDecision>(),
                MatchSummaries = matchSummariesDict.GetValueOrDefault(t.Id, new List<string>()),
                SearchQuery = string.IsNullOrWhiteSpace(q) ? null : q.Trim()
            });
        }

        if (!string.IsNullOrWhiteSpace(status))
            items = items.Where(i => string.Equals(i.DisplayStatus, status, StringComparison.OrdinalIgnoreCase)).ToList();
        
        if (hasConflicts.HasValue)
        {
            if (hasConflicts.Value) items = items.Where(i => i.ConflictsCount > 0).ToList();
            else items = items.Where(i => i.ConflictsCount == 0).ToList();
        }

        if (hasUnscheduled.HasValue)
        {
            if (hasUnscheduled.Value) items = items.Where(i => i.UnscheduledSessionsCount > 0).ToList();
            else items = items.Where(i => i.UnscheduledSessionsCount == 0).ToList();
        }

        var vm = new TimetablesIndexVm
        {
            TotalTimetables = items.Count,
            DraftCount = items.Count(i => i.DisplayStatus == "Draft"),
            GeneratedCount = items.Count(i => i.DisplayStatus == "Generated"),
            PublishedCount = items.Count(i => i.DisplayStatus == "Published"),
            WithConflictsCount = items.Count(i => i.ConflictsCount > 0),
            AverageCompletion = items.Count == 0 ? 0 : (int)Math.Round(items.Average(i => i.CompletionPercentage)),
            SearchTerm = q, SelectedSemesterId = semesterId, SelectedProgramId = programId, SelectedStudyYear = studyYear, SelectedStatus = status,
            OnlyConflicts = onlyConflicts, HasConflicts = hasConflicts, HasUnscheduled = hasUnscheduled,
            Semesters = semesters, Programs = programs, Timetables = items,
        };

        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        int uid = int.TryParse(uidStr, out var parsedUid) ? parsedUid : 0;
        var permSvc = HttpContext.RequestServices.GetService<UniversityTimetablingSystem.Infrastructure.Services.IPermissionService>();
        if (permSvc != null)
        {
            ViewBag.CanViewApprovalMatrix = await permSvc.HasPermissionAsync(uid, "Timetables.ViewApprovalMatrix");
        }

        return View(vm);
    }

    private async Task<int> ComputeRequiredAsync(int semesterId, int? programId = null)
    {
        var courses = await _db.Courses.AsNoTracking()
            .Where(c => (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == semesterId)) && c.IsActive && (!programId.HasValue || c.CoursePrograms.Any(cp => cp.ProgramId == programId)))
            .Select(c => new { c.Id, c.SessionsPerWeek, c.LabSessionsPerWeek }).ToListAsync();
        if (!courses.Any()) return 0;
        var courseIds = courses.Select(c => c.Id).ToList();
        var groupCounts = await _db.CourseGroups.AsNoTracking()
            .Where(cg => courseIds.Contains(cg.CourseId))
            .GroupBy(cg => cg.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);
        var total = 0;
        foreach (var c in courses)
        {
            var g = groupCounts.GetValueOrDefault(c.Id, 0);
            total += Math.Max(1, g) * (Math.Max(0, c.SessionsPerWeek) + Math.Max(0, c.LabSessionsPerWeek));
        }
        return total;
    }

    // -------------------- CREATE --------------------
    [HttpGet]
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    public async Task<IActionResult> Create()
    {
        await LoadSemesters();
        return View(new TimetableCreateVm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    public async Task<IActionResult> Create(TimetableCreateVm m, [FromServices] UniversityTimetablingSystem.Web.Services.ISchedulingReadinessService readinessService, [FromServices] UniversityTimetablingSystem.Web.Services.ILabSplitPreviewService labSplitService, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService)
    {
        if (!ModelState.IsValid) { await LoadSemesters(); return View(m); }

        if (!m.StudyYear.HasValue || m.StudyYear <= 0) { ModelState.AddModelError(nameof(m.StudyYear), L.Lang() == "ar" ? "يجب اختيار السنة الدراسية" : "Study Year is required."); await LoadSemesters(); return View(m); }

        var dup = await _db.Timetables.AnyAsync(t => t.SemesterId == m.SemesterId && t.Name == m.Name);
        if (dup) { ModelState.AddModelError(nameof(m.Name), "A timetable with this name already exists in the selected semester."); await LoadSemesters(); return View(m); }

        // Active Timetable Duplicate Guard
        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
        var hasActive = await _db.Timetables.AnyAsync(t => 
            t.SemesterId == m.SemesterId && 
            t.ProgramId == m.ProgramId && 
            t.StudyYear == m.StudyYear &&
            resourceHoldingStatuses.Contains(t.Status));
            
        if (hasActive)
        {
            ModelState.AddModelError(string.Empty, "An active (Resource-Holding) timetable already exists for this Program, Year, and Semester. Please Archive or Delete it before creating a new one.");
            await LoadSemesters();
            return View(m);
        }

        await using var tx = await _db.Database.BeginTransactionAsync();

        var entity = new Timetable
        {
            Name = m.Name.Trim(),
            SemesterId = m.SemesterId,
            ProgramId = m.ProgramId > 0 ? m.ProgramId : null,
            StudyYear = m.StudyYear > 0 ? m.StudyYear : null,
            AllowedDays = m.AllowedDays != null && m.AllowedDays.Count > 0
                ? Timetable.SerializeAllowedDays(m.AllowedDays)
                : "Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday",
            SelectedGroupIds = m.SelectedGroupIds.Any() ? string.Join(",", m.SelectedGroupIds) : null,
            AllowedTimeSlotIds = m.AllowedTimeSlotIds.Any() ? string.Join(",", m.AllowedTimeSlotIds) : null,
            MaxHoursPerGroupPerDay = m.MaxHoursPerGroupPerDay,
            RespectInstructorAvailability = m.RespectInstructorAvailability,
            RespectRoomCapacity = m.RespectRoomCapacity,
            RespectRoomType = m.RespectRoomType,
            AvoidSameCourseSameDay = m.AvoidSameCourseSameDay,
            AvoidConsecutiveHeavySessions = m.AvoidConsecutiveHeavySessions,
            BalanceSessionsAcrossWeek = m.BalanceSessionsAcrossWeek,
            PreferMorningSlots = m.PreferMorningSlots,
            AllowUnassignedInstructor = m.AllowUnassignedInstructor,
            AllowFallbackDepartmentInstructor = m.AllowFallbackDepartmentInstructor,
            IncludeUnlinkedCoursesForAllProgramGroups = m.IncludeUnlinkedCoursesForAllProgramGroups,
            GenerationBehavior = m.GenerationBehavior,
            Notes = m.Notes,
            Status = TimetableStatus.Draft,
            CreatedAt = DateTime.UtcNow,
        };
        _db.Timetables.Add(entity);
        await _db.SaveChangesAsync();

        await _audit.LogCreateAsync("Timetables", "Timetable", entity.Id, entity.Name, $"Created new timetable {entity.Name}", new { entity.Name, entity.SemesterId, entity.ProgramId, entity.Status });
        await _actSvc.LogAsync(entity.Id, "TimetableCreated", "Timetable created", $"Timetable \"{entity.Name}\" was created.");

        // Phase 3-A: Save Adopted Lab Split Plan
        bool isAdopted = m.IsLabSplitPlanAdopted || (!string.IsNullOrWhiteSpace(m.LabSplitPlanJson) && m.LabSplitPlanJson.Contains("adopted", StringComparison.OrdinalIgnoreCase));

        if (isAdopted)
        {
            if (string.IsNullOrWhiteSpace(m.LabSplitPlanJson))
            {
                await tx.RollbackAsync();
                ModelState.AddModelError("", "Lab split plan was marked as adopted but no plan data was received.");
                await LoadSemesters();
                return View(m);
            }

            try
            {
                var selectedGroupIds = m.SelectedGroupIds ?? new List<int>();
                var splitReq = new UniversityTimetablingSystem.Web.ViewModels.LabSplitPreviewRequestVm
                {
                    ProgramId = m.ProgramId,
                    StudyYear = m.StudyYear > 0 ? m.StudyYear : null,
                    SemesterId = m.SemesterId,
                    SelectedGroupIds = selectedGroupIds
                };
                
                string? inputSignature = m.LabSplitInputSignature;
                if (string.IsNullOrWhiteSpace(inputSignature))
                {
                    try 
                    {
                        using var jsonDoc = System.Text.Json.JsonDocument.Parse(m.LabSplitPlanJson);
                        inputSignature = jsonDoc.RootElement.TryGetProperty("inputSignature", out var sigEl1) ? sigEl1.GetString() : 
                                         (jsonDoc.RootElement.TryGetProperty("InputSignature", out var sigEl2) ? sigEl2.GetString() : null);
                    } 
                    catch {}
                }
                
                var currentSignature = labSplitService.GenerateInputSignature(splitReq);

                if (inputSignature != currentSignature)
                {
                    await tx.RollbackAsync();
                    ModelState.AddModelError("", "Lab split plan is outdated. Please preview and adopt again.");
                    await LoadSemesters();
                    return View(m);
                }
                
                var splitPlan = await labSplitService.GeneratePreviewAsync(splitReq);
                if (splitPlan != null && splitPlan.Courses.Any())
                {
                    var oldSplits = await _db.TimetableLabSubgroups.Where(s => s.TimetableId == entity.Id).ToListAsync();
                    if (oldSplits.Any()) { _db.TimetableLabSubgroups.RemoveRange(oldSplits); }

                    foreach (var cs in splitPlan.Courses)
                    {
                        foreach (var gs in cs.Groups)
                        {
                            if (!gs.NeedsSplit)
                            {
                                var sub = new TimetableLabSubgroup
                                {
                                    TimetableId = entity.Id, CourseId = cs.CourseId, ProgramId = m.ProgramId, SemesterId = m.SemesterId,
                                    StudyYear = m.StudyYear > 0 ? m.StudyYear : null, OriginalStudentGroupId = gs.GroupId,
                                    Name = gs.MainGroupName, Sequence = 1, StudentCount = gs.StudentCount,
                                    SessionKind = cs.SessionType, PracticalInstructorId = cs.PracticalInstructorId,
                                    RecommendedRoomId = gs.RecommendedRoomId, RecommendedRoomCapacity = gs.RecommendedLabCapacity,
                                    EffectiveLabCapacity = cs.EffectiveLabCapacity, WastedSeats = gs.WastedSeats, IsSplitRequired = false,
                                    CreatedAtUtc = DateTime.UtcNow
                                };
                                _db.TimetableLabSubgroups.Add(sub);
                            }
                            else
                            {
                                foreach (var subItem in gs.Subgroups)
                                {
                                    var sub = new TimetableLabSubgroup
                                    {
                                        TimetableId = entity.Id, CourseId = cs.CourseId, ProgramId = m.ProgramId, SemesterId = m.SemesterId,
                                        StudyYear = m.StudyYear > 0 ? m.StudyYear : null, OriginalStudentGroupId = gs.GroupId,
                                        Name = subItem.SubgroupName, Sequence = subItem.Sequence, StudentCount = subItem.StudentCount,
                                        SessionKind = cs.SessionType, PracticalInstructorId = cs.PracticalInstructorId,
                                        RecommendedRoomId = subItem.RecommendedRoomId, RecommendedRoomCapacity = subItem.RecommendedLabCapacity,
                                        EffectiveLabCapacity = cs.EffectiveLabCapacity, WastedSeats = subItem.WastedSeats, IsSplitRequired = true,
                                        CreatedAtUtc = DateTime.UtcNow
                                    };
                                    _db.TimetableLabSubgroups.Add(sub);
                                }
                            }
                        }
                    }
                    await _db.SaveChangesAsync();
                    
                    var savedCount = await _db.TimetableLabSubgroups.CountAsync(s => s.TimetableId == entity.Id);
                    if (savedCount == 0)
                    {
                        await tx.RollbackAsync();
                        ModelState.AddModelError("", "Lab split plan was adopted but no lab subgroups were persisted. Generation was stopped to avoid scheduling practical sessions with main group capacity.");
                        await LoadSemesters();
                        return View(m);
                    }
                    else
                    {
                        await _actSvc.LogAsync(entity.Id, "LabSplitPlanAdopted", "Lab split plan adopted", $"A lab split plan was adopted during creation. Created {savedCount} subgroups.");
                    }
                }
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                ModelState.AddModelError("", "Failed to save Lab Split Plan: " + ex.Message);
                await LoadSemesters();
                return View(m);
            }
        }

        await tx.CommitAsync();

        if (m.CreateAndGenerate)
        {
            var allowedDaysList = m.AllowedDays ?? new List<string>();
            var allowedTimeSlotIds = m.AllowedTimeSlotIds ?? new List<int>();
            var selectedGroupIds = m.SelectedGroupIds ?? new List<int>();
            
            var req = new UniversityTimetablingSystem.Web.ViewModels.CheckReadinessRequest {
                SemesterId = m.SemesterId, ProgramId = m.ProgramId, StudyYear = m.StudyYear > 0 ? m.StudyYear : null,
                SelectedGroupIds = selectedGroupIds, AllowedDays = allowedDaysList, AllowedTimeSlotIds = allowedTimeSlotIds,
                AllowUnassignedInstructor = m.AllowUnassignedInstructor, IncludeUnlinkedCoursesForAllProgramGroups = m.IncludeUnlinkedCoursesForAllProgramGroups,
                MaxHoursPerGroupPerDay = m.MaxHoursPerGroupPerDay,
                CheckCoursesWithoutLinkedGroups = m.CheckCoursesWithoutLinkedGroups,
                CheckCoursesWithoutInstructor = m.CheckCoursesWithoutInstructor,
                CheckZeroRequiredSessions = m.CheckZeroRequiredSessions,
                CheckRoomTypeCompatibility = m.CheckRoomTypeCompatibility,
                CheckGroupCapacityAgainstRooms = m.CheckGroupCapacityAgainstRooms,
                CheckEnoughAvailableSlots = m.CheckEnoughAvailableSlots,
                CheckInstructorAvailabilityConfigured = m.CheckInstructorAvailabilityConfigured,
                CheckTooFewSuitableRooms = m.CheckTooFewSuitableRooms,
                CheckStrictMaxHoursPerDay = m.CheckStrictMaxHoursPerDay,
                CheckLegacyFallbackPlanItems = m.CheckLegacyFallbackPlanItems,
                RespectInstructorAvailability = m.RespectInstructorAvailability
            };
            var readiness = await readinessService.CheckReadinessForCreateAsync(req);
            
            if (!readiness.CanGenerate)
            {
                TempData["Success"] = "Timetable created, but could not generate schedule due to critical readiness issues (e.g. courses without linked groups).";
                return RedirectToAction(nameof(Details), new { id = entity.Id });
            }

            await GenerateInternalAsync(entity);
            await conflictService.RecalculateTimetableConflictsAsync(entity.Id);
            await _audit.LogAsync("Timetables.Generate", "Timetables", "Timetable", entity.Id, entity.Name, $"Generated timetable schedule for {entity.Name}");
            TempData["Success"] = $"Timetable created and generation started.";
            return RedirectToAction(nameof(Details), new { id = entity.Id });
        }

        TempData["Success"] = "Timetable created. Click Generate to build the schedule.";
        return RedirectToAction(nameof(Details), new { id = entity.Id });
    }

    // -------------------- EDIT GENERATION SETTINGS --------------------
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpGet]
    public async Task<IActionResult> EditGenerationSettings(int id)
    {
        var t = await _db.Timetables.FindAsync(id);
        if (t == null) return NotFound();

        if (t.Status == TimetableStatus.Published)
        {
            TempData["Warning"] = "This timetable is published. Editing generation settings may require unpublishing or creating a new version.";
        }

        var m = new TimetableCreateVm
        {
            Name = t.Name,
            SemesterId = t.SemesterId,
            ProgramId = t.ProgramId ?? 0,
            StudyYear = t.StudyYear,
            AllowedDays = t.GetAllowedDaysList().Select(d => d.ToString()).ToList(),
            AllowedTimeSlotIds = ParseIntCsv(t.AllowedTimeSlotIds),
            SelectedGroupIds = ParseIntCsv(t.SelectedGroupIds),
            MaxHoursPerGroupPerDay = t.MaxHoursPerGroupPerDay,
            RespectInstructorAvailability = t.RespectInstructorAvailability,
            RespectRoomCapacity = t.RespectRoomCapacity,
            RespectRoomType = t.RespectRoomType,
            AvoidSameCourseSameDay = t.AvoidSameCourseSameDay,
            AvoidConsecutiveHeavySessions = t.AvoidConsecutiveHeavySessions,
            BalanceSessionsAcrossWeek = t.BalanceSessionsAcrossWeek,
            PreferMorningSlots = t.PreferMorningSlots,
            AllowUnassignedInstructor = t.AllowUnassignedInstructor,
            AllowFallbackDepartmentInstructor = t.AllowFallbackDepartmentInstructor,
            IncludeUnlinkedCoursesForAllProgramGroups = t.IncludeUnlinkedCoursesForAllProgramGroups,
            GenerationBehavior = t.GenerationBehavior,
            Notes = t.Notes
        };

        await LoadSemesters();
        ViewBag.TimetableId = id;
        return View(m);
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditGenerationSettings(int id, TimetableCreateVm m)
    {
        var ttGuard = await _db.Timetables.FindAsync(id);
        if (ttGuard != null && !CanModifyTimetable(ttGuard)) return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be edited.") });
        if (!ModelState.IsValid) { await LoadSemesters(); ViewBag.TimetableId = id; return View(m); }

        var t = await _db.Timetables.FindAsync(id);
        if (t == null) return NotFound();

        // Update properties
        t.Name = m.Name.Trim();
        t.SemesterId = m.SemesterId;
        t.ProgramId = m.ProgramId > 0 ? m.ProgramId : null;
        t.StudyYear = m.StudyYear > 0 ? m.StudyYear : null;
        t.AllowedDays = m.AllowedDays != null && m.AllowedDays.Count > 0
            ? Timetable.SerializeAllowedDays(m.AllowedDays)
            : "Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday";
        t.SelectedGroupIds = m.SelectedGroupIds.Any() ? string.Join(",", m.SelectedGroupIds) : null;
        t.AllowedTimeSlotIds = m.AllowedTimeSlotIds.Any() ? string.Join(",", m.AllowedTimeSlotIds) : null;
        t.MaxHoursPerGroupPerDay = m.MaxHoursPerGroupPerDay;
        t.RespectInstructorAvailability = m.RespectInstructorAvailability;
        t.RespectRoomCapacity = m.RespectRoomCapacity;
        t.RespectRoomType = m.RespectRoomType;
        t.AvoidSameCourseSameDay = m.AvoidSameCourseSameDay;
        t.AvoidConsecutiveHeavySessions = m.AvoidConsecutiveHeavySessions;
        t.BalanceSessionsAcrossWeek = m.BalanceSessionsAcrossWeek;
        t.PreferMorningSlots = m.PreferMorningSlots;
        t.AllowUnassignedInstructor = m.AllowUnassignedInstructor;
        t.AllowFallbackDepartmentInstructor = m.AllowFallbackDepartmentInstructor;
        t.IncludeUnlinkedCoursesForAllProgramGroups = m.IncludeUnlinkedCoursesForAllProgramGroups;
        t.GenerationBehavior = m.GenerationBehavior;
        t.Notes = m.Notes;


        await _db.SaveChangesAsync();

        await _audit.LogUpdateAsync("Timetables", "Timetable", t.Id, t.Name, $"Updated generation settings for timetable {t.Name}", new { m });
        await _actSvc.LogAsync(t.Id, "GenerationSettingsUpdated", "Generation settings updated", "Generation settings were updated.");

        TempData["Success"] = "Settings saved successfully. Regenerate the timetable to apply them to sessions.";
        return RedirectToAction(nameof(Details), new { id = t.Id });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RegenerateWithUpdatedSettings(int id, TimetableCreateVm m, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService)
    {
        var ttGuard = await _db.Timetables.FindAsync(id);
        if (ttGuard != null && !CanModifyTimetable(ttGuard)) return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be regenerated.") });
        if (!ModelState.IsValid) { await LoadSemesters(); ViewBag.TimetableId = id; return View("EditGenerationSettings", m); }

        var t = await _db.Timetables.FindAsync(id);
        if (t == null) return NotFound();

        if (t.Status == TimetableStatus.Published) {
            TempData["Error"] = "Published timetables cannot be regenerated unless they are unpublished or duplicated.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var oldEntriesCount = await _db.ScheduleEntries.CountAsync(e => e.TimetableId == id);
        var oldUnscheduledCount = await _db.UnscheduledSessions.CountAsync(u => u.TimetableId == id);

        // Update properties
        t.Name = m.Name.Trim();
        t.SemesterId = m.SemesterId;
        t.ProgramId = m.ProgramId > 0 ? m.ProgramId : null;
        t.StudyYear = m.StudyYear > 0 ? m.StudyYear : null;
        t.AllowedDays = m.AllowedDays != null && m.AllowedDays.Count > 0
            ? Timetable.SerializeAllowedDays(m.AllowedDays)
            : "Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday";
        t.SelectedGroupIds = m.SelectedGroupIds.Any() ? string.Join(",", m.SelectedGroupIds) : null;
        t.AllowedTimeSlotIds = m.AllowedTimeSlotIds.Any() ? string.Join(",", m.AllowedTimeSlotIds) : null;
        t.MaxHoursPerGroupPerDay = m.MaxHoursPerGroupPerDay;
        t.RespectInstructorAvailability = m.RespectInstructorAvailability;
        t.RespectRoomCapacity = m.RespectRoomCapacity;
        t.RespectRoomType = m.RespectRoomType;
        t.AvoidSameCourseSameDay = m.AvoidSameCourseSameDay;
        t.AvoidConsecutiveHeavySessions = m.AvoidConsecutiveHeavySessions;
        t.BalanceSessionsAcrossWeek = m.BalanceSessionsAcrossWeek;
        t.PreferMorningSlots = m.PreferMorningSlots;
        t.AllowUnassignedInstructor = m.AllowUnassignedInstructor;
        t.AllowFallbackDepartmentInstructor = m.AllowFallbackDepartmentInstructor;
        t.IncludeUnlinkedCoursesForAllProgramGroups = m.IncludeUnlinkedCoursesForAllProgramGroups;
        
        // Force full regeneration to replace all existing entries
        t.GenerationBehavior = "RegenerateEverything";
        t.Notes = m.Notes;

        await _db.SaveChangesAsync();

        GenerationResult result;
        try
        {
            result = await GenerateInternalAsync(t);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to regenerate timetable {TimetableId} with updated settings", id);
            TempData["Error"] = "Timetable regeneration failed. Please review the logs and try again.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var conflictSummary = await conflictService.RecalculateTimetableConflictsAsync(id);

        try
        {
            await _audit.LogAsync("Timetables.RegenerateWithUpdatedSettings", "Timetables", "Timetable", t.Id, t.Name,
                $"Regenerated timetable. Old Entries: {oldEntriesCount}, Old Unscheduled: {oldUnscheduledCount}. New Entries: {result.Entries.Count}, New Unscheduled: {result.Unscheduled}.",
                null,
                new { t.Id, OldEntriesCount = oldEntriesCount, OldUnscheduledCount = oldUnscheduledCount, NewEntriesCount = result.Entries.Count, NewUnscheduledCount = result.Unscheduled });
                
            await _actSvc.LogAsync(t.Id, "TimetableRegenerated", "Timetable regenerated", $"Regenerated timetable. Old Entries: {oldEntriesCount}, Old Unscheduled: {oldUnscheduledCount}. New Entries: {result.Entries.Count}, New Unscheduled: {result.Unscheduled}.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Activity log failed for timetable regeneration {TimetableId}", id);
        }

        TempData["Success"] = "Timetable regenerated successfully with updated settings.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // -------------------- DETAILS --------------------
    public async Task<IActionResult> Details(int id, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, 
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService,
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableActivityService actSvc,
        string view = "grid", bool edit = false,
        int? courseId = null, int? groupId = null, int? instructorId = null, int? roomId = null,
        int? programId = null, int? departmentId = null, DayOfWeekEnum? day = null,
        bool unscheduledOnly = false, bool conflictsOnly = false, string? q = null, string? highlight = null)
    {
        var vm = await BuildDetailsAsync(id);
        if (vm == null) return NotFound();
        
        if (!string.IsNullOrWhiteSpace(highlight))
        {
            var qLower = highlight.Trim().ToLower();
            vm.HighlightQuery = highlight;
            foreach (var s in vm.Sessions)
            {
                if (s.CourseCode.ToLower().Contains(qLower) || 
                    s.CourseName.ToLower().Contains(qLower) || 
                    s.InstructorName.ToLower().Contains(qLower) || 
                    s.InstructorCode.ToLower().Contains(qLower))
                {
                    s.IsHighlighted = true;
                }
            }
        }

        // Fetch real conflicts from the new resolver
        vm.ConflictSummary = await conflictService.GetConflictSummaryAsync(id);
        vm.ConflictsList = await conflictService.GetConflictsByTimetableAsync(id);
        vm.ConflictsCount = vm.ConflictSummary.PendingCount; // Set the badge counter to only pending conflicts

        // Phase 2: Approval Matrix
        var activeRequest = await approvalService.GetActiveRequestAsync(id);
        vm.HasActiveApprovalRequest = activeRequest != null;
        if (activeRequest != null)
        {
            vm.CurrentApprovalRequestStatus = activeRequest.Status;
            vm.ApprovalMatrix = await approvalService.GetApprovalMatrixAsync(id);
        }

        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        int uid = int.TryParse(uidStr, out var parsedUid) ? parsedUid : 0;
        bool canSubmit = await permissionService.HasPermissionAsync(uid, "Timetables.SubmitForApproval");
        
        vm.CanSubmitForApproval = canSubmit && 
                                  !vm.HasActiveApprovalRequest && 
                                  vm.Timetable.Status != Domain.Enums.TimetableStatus.Published &&
                                  vm.Timetable.Status != Domain.Enums.TimetableStatus.Archived &&
                                  vm.Timetable.Entries.Any();

        // Phase 3: Reviewer Setup
        vm.HasReviewApprovalPermission = await permissionService.HasPermissionAsync(uid, "Timetables.ReviewApproval");
        if (vm.HasReviewApprovalPermission)
        {
            vm.ReviewerDecision = await approvalService.GetReviewerDecisionForTimetableAsync(id, uid);
        }
        
        bool canViewMatrix = await permissionService.HasPermissionAsync(uid, "Timetables.ViewApprovalMatrix");
        ViewBag.CanViewApprovalMatrix = canViewMatrix;

        if (canViewMatrix)
        {
            vm.ApprovalHistory = await approvalService.GetApprovalHistoryAsync(id);
        }

        vm.CanResubmitForApproval = canSubmit &&
                                    canViewMatrix &&
                                    vm.HasActiveApprovalRequest &&
                                    vm.ApprovalMatrix.Any(d => d.Decision == Domain.Enums.ApprovalDecisionStatus.Rejected) &&
                                    (vm.Timetable.Status == Domain.Enums.TimetableStatus.NeedsRevision || vm.CurrentApprovalRequestStatus == Domain.Enums.ApprovalRequestStatus.NeedsRevision) &&
                                    vm.Timetable.Status != Domain.Enums.TimetableStatus.Published &&
                                    vm.Timetable.Status != Domain.Enums.TimetableStatus.Archived;

        bool canPublish = await permissionService.HasPermissionAsync(uid, "Timetables.PublishApproved");
        vm.CanPublishApproved = canPublish &&
                                vm.Timetable.Status == Domain.Enums.TimetableStatus.Approved &&
                                vm.HasActiveApprovalRequest &&
                                vm.CurrentApprovalRequestStatus == Domain.Enums.ApprovalRequestStatus.Approved &&
                                vm.ApprovalMatrix.Any() &&
                                vm.ApprovalMatrix.All(d => d.Decision == Domain.Enums.ApprovalDecisionStatus.Approved) &&
                                vm.Timetable.Status != Domain.Enums.TimetableStatus.Published &&
                                vm.Timetable.Status != Domain.Enums.TimetableStatus.Archived;

        bool canViewActivityHistory = await permissionService.HasPermissionAsync(uid, "Timetables.ViewActivityHistory");
        if (canViewActivityHistory)
        {
            vm.ActivityLogs = await actSvc.GetForTimetableAsync(id);
        }

        ViewBag.View = view;
        ViewBag.EditMode = edit;
        ViewBag.Filters = new
        {
            courseId, groupId, instructorId, roomId, programId, departmentId, day,
            unscheduledOnly, conflictsOnly, q
        };
        return View(vm);
    }

    private async Task<TimetableDetailsVm?> BuildDetailsAsync(int id)
    {
        var t = await _db.Timetables.Include(x => x.Semester).Include(x => x.Program)
            .Include(x => x.Entries).ThenInclude(e => e.Course).ThenInclude(c => c!.CoursePrograms).ThenInclude(cp => cp.Program).ThenInclude(p => p!.Department)
            .Include(x => x.Entries).ThenInclude(e => e.Instructor)
            .Include(x => x.Entries).ThenInclude(e => e.Room)
            .Include(x => x.Entries).ThenInclude(e => e.Group)
            .Include(x => x.Entries).ThenInclude(e => e.TimetableLabSubgroup)
            .Include(x => x.Entries).ThenInclude(e => e.TimeSlot)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return null;

        var allSlots = await _db.TimeSlots.AsNoTracking().OrderBy(s => s.OrderIndex).ToListAsync();
        var allowedSlotIds = ParseIntCsv(t.AllowedTimeSlotIds);
        
        var usedSlotIds = t.Entries.Select(e => e.TimeSlotId).Distinct().ToList();

        List<TimeSlot> slots;
        if (allowedSlotIds.Any())
        {
            slots = allSlots.Where(s => allowedSlotIds.Contains(s.Id) || usedSlotIds.Contains(s.Id)).ToList();
        }
        else
        {
            slots = usedSlotIds.Any() 
                ? allSlots.Where(s => usedSlotIds.Contains(s.Id)).ToList() 
                : allSlots.Where(s => s.IsActive).ToList();
        }
        slots = slots.OrderBy(s => s.OrderIndex).ToList();
        var allowedDays = t.GetAllowedDaysList();
        var days = allowedDays.Any() ? allowedDays : WorkingDays.ToList();

        var sessions = t.Entries.Select(e => new TimetableSessionVm
        {
            Id = e.Id,
            CourseId = e.CourseId,
            CourseCode = e.Course?.Code ?? "",
            CourseName = e.Course?.NameEn ?? "",
            GroupId = e.GroupId,
            GroupCode = e.Group?.Code ?? "",
            TimetableLabSubgroupId = e.TimetableLabSubgroupId,
            TimetableLabSubgroupName = e.TimetableLabSubgroup?.Name,
            GroupStudentCount = e.Group?.StudentsCount ?? 0,
            LabSubgroupStudentCount = e.TimetableLabSubgroup?.StudentCount,
            InstructorId = e.InstructorId,
            InstructorName = e.Instructor?.NameEn ?? "",
            InstructorCode = e.Instructor?.Code ?? "",
            RoomId = e.RoomId,
            RoomCode = e.Room?.Code ?? "",
            RoomName = e.Room?.Name ?? "",
            Day = e.Day,
            TimeSlotId = e.TimeSlotId,
            TimeSlotDisplay = e.TimeSlot?.Name ?? "",
            SessionType = e.IsPractical ? CourseType.Practical : CourseType.Theory,
            DurationMinutes = e.DurationMinutes > 0 ? e.DurationMinutes : 90,
            Notes = e.Notes,
            ProgramId = e.Course?.CoursePrograms.FirstOrDefault()?.ProgramId,
            ProgramName = e.Course?.CoursePrograms.FirstOrDefault()?.Program?.NameEn,
            DepartmentId = e.Course?.CoursePrograms.FirstOrDefault()?.Program?.DepartmentId,
            HasConflict = e.HasConflict,
            ConflictNotes = e.ConflictNotes,
        }).ToList();

        var required = await GetRequiredCourseGroupsAsync(t);
        var scheduledByPair = sessions.GroupBy(s => (s.CourseId, s.GroupId)).ToDictionary(g => g.Key, g => g.Count());
        var unscheduled = new List<UnscheduledItemVm>();
        foreach (var r in required)
        {
            var sched = scheduledByPair.GetValueOrDefault((r.CourseId, r.GroupId), 0);
            var missing = r.Required - sched;
            if (missing > 0)
                unscheduled.Add(new UnscheduledItemVm
                {
                    CourseId = r.CourseId, CourseCode = r.CourseCode, CourseName = r.CourseName,
                    GroupId = r.GroupId, GroupCode = r.GroupCode,
                    InstructorId = r.InstructorId, InstructorName = r.InstructorName,
                    Required = r.Required, Scheduled = sched, Missing = missing,
                    Reason = sched == 0 ? "No slot found / not generated yet" : "Partially scheduled",
                });
        }

        var latestRun = await _db.GenerationRuns.AsNoTracking()
            .Where(r => r.TimetableId == id && r.CompletedAt != null)
            .OrderByDescending(r => r.StartedAt)
            .FirstOrDefaultAsync();
        if (latestRun != null)
        {
            var savedUnscheduled = await _db.UnscheduledSessions.AsNoTracking()
                .Where(u => u.GenerationRunId == latestRun.Id)
                .OrderBy(u => u.CourseCode).ThenBy(u => u.StudentGroupCode).ThenBy(u => u.SessionType).ThenBy(u => u.SessionIndex)
                .ToListAsync();

            unscheduled = savedUnscheduled.Select(u => new UnscheduledItemVm
            {
                Id = u.Id,
                CourseId = u.CourseId ?? 0,
                CourseCode = u.CourseCode ?? "",
                CourseName = u.CourseName ?? "",
                GroupId = u.StudentGroupId ?? 0,
                GroupCode = u.StudentGroupCode ?? "",
                TimetableLabSubgroupId = u.TimetableLabSubgroupId,
                TimetableLabSubgroupName = u.TimetableLabSubgroupName,
                InstructorId = u.InstructorId,
                InstructorName = u.InstructorName,
                Required = 1,
                Scheduled = 0,
                Missing = 1,
                SessionType = u.SessionType,
                SessionIndex = u.SessionIndex,
                RequiredRoomType = u.RequiredRoomType,
                FailureReasonCode = u.FailureReasonCode,
                FailureReasonTitle = u.FailureReasonTitle,
                FailureReasonDetails = u.FailureReasonDetails,
                TriedDaysCount = u.TriedDaysCount,
                TriedTimeSlotsCount = u.TriedTimeSlotsCount,
                TriedRoomsCount = u.TriedRoomsCount,
                TriedInstructorsCount = u.TriedInstructorsCount,
                Reason = u.FailureReasonTitle
            }).ToList();
        }

        var totalRequired = required.Sum(r => r.Required);
        if (latestRun != null) totalRequired = latestRun.TotalRequiredSessions;
        var pct = totalRequired == 0 ? 0 : (int)Math.Round(sessions.Count() * 100.0 / totalRequired);
        if (pct > 100) pct = 100;

        var vm = new TimetableDetailsVm
        {
            Timetable = t,
            DisplayStatus = (t.Status == TimetableStatus.Draft && sessions.Any()) ? "Generated" : t.Status.ToString(),
            AllowedDays = days,
            ProgramId = t.ProgramId,
            ProgramName = t.Program?.NameEn,
            CompletionPercentage = pct,
            TotalSessions = totalRequired,
            ScheduledSessions = sessions.Count(),
            UnscheduledSessions = unscheduled.Sum(u => u.Missing),
            ConflictsCount = 0,
            RoomsUsedCount = sessions.Select(s => s.RoomId).Distinct().Count(),
            InstructorsUsedCount = sessions.Select(s => s.InstructorId).Distinct().Count(),
            GroupsCoveredCount = sessions.Select(s => s.GroupId).Distinct().Count(),
            LatestGenerationRunId = latestRun?.Id,
            LatestGenerationStartedAt = latestRun?.StartedAt,
            LatestGenerationStatus = latestRun?.Status,
            TimeSlots = slots,
            Days = days,
            Sessions = sessions,
            UnscheduledItems = unscheduled,
            Courses = await _db.Courses.AsNoTracking().Include(c => c.CourseInstructors)
                .Where(c => (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == t.SemesterId)) && (!t.ProgramId.HasValue || c.CoursePrograms.Any(cp => cp.ProgramId == t.ProgramId)))
                .OrderBy(c => c.Code).ToListAsync(),
            Groups = await _db.Groups.AsNoTracking()
                .Where(g => g.SemesterId == t.SemesterId && (!t.ProgramId.HasValue || g.ProgramId == t.ProgramId))
                .OrderBy(g => g.Code).ToListAsync(),
            Instructors = await _db.Instructors.AsNoTracking().OrderBy(i => i.NameEn).ToListAsync(),
            Rooms = await _db.Rooms.AsNoTracking().OrderBy(r => r.Code).ToListAsync(),
            Programs = await _db.Programs.AsNoTracking().OrderBy(p => p.NameEn).ToListAsync(),
            Departments = await _db.Departments.AsNoTracking().OrderBy(d => d.NameEn).ToListAsync(),
        };
        vm.ByGroup = sessions.GroupBy(s => s.GroupId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Day).ThenBy(x => x.TimeSlotId).ToList());
        vm.ByInstructor = sessions.GroupBy(s => s.InstructorId ?? 0).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Day).ThenBy(x => x.TimeSlotId).ToList());
        vm.ByRoom = sessions.GroupBy(s => s.RoomId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Day).ThenBy(x => x.TimeSlotId).ToList());
        vm.ByProgram = sessions.Where(s => s.ProgramId.HasValue).GroupBy(s => s.ProgramId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Day).ThenBy(x => x.TimeSlotId).ToList());

        // Phase 2C: Group Load Analysis
        var runId = vm.LatestGenerationRunId;
        var unscheduledSessionsRaw = Array.Empty<UniversityTimetablingSystem.Domain.Entities.UnscheduledSession>();
        if (runId.HasValue)
        {
            unscheduledSessionsRaw = await _db.UnscheduledSessions
                .AsNoTracking()
                .Where(u => u.GenerationRunId == runId.Value && u.StudentGroupId != null)
                .ToArrayAsync();
        }

        List<int> selectedGroupIds = new List<int>();
        if (!string.IsNullOrWhiteSpace(t.SelectedGroupIds))
        {
            selectedGroupIds = t.SelectedGroupIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s, out var i) ? i : 0)
                .Where(i => i > 0).ToList();
        }

        var loadGroupsQuery = _db.Groups.AsNoTracking().Where(g => g.IsActive && g.SemesterId == t.SemesterId && g.ProgramId == t.ProgramId);
        if (selectedGroupIds.Any())
        {
            loadGroupsQuery = loadGroupsQuery.Where(g => selectedGroupIds.Contains(g.Id));
        }
        var loadGroups = await loadGroupsQuery.ToListAsync();

        var loadCourses = await _db.Courses.AsNoTracking()
            .Include(c => c.CourseGroups)
            .Include(c => c.CoursePrograms)
            .Where(c => c.IsActive && (!c.CourseSemesters.Any() || c.CourseSemesters.Any(cs => cs.SemesterId == t.SemesterId)) && (!t.ProgramId.HasValue || !c.CoursePrograms.Any() || c.CoursePrograms.Any(cp => cp.ProgramId == t.ProgramId)))
            .ToListAsync();

        int availableGroupSlots = days.Count * slots.Count;

        var groupRequiredSessionsDict = new Dictionary<int, int>();
        foreach(var g in loadGroups) groupRequiredSessionsDict[g.Id] = 0;

        foreach(var course in loadCourses)
        {
            var linkedGroupIds = course.CourseGroups.Select(cg => cg.GroupId).ToHashSet();
            var courseGroups = loadGroups.Where(g => linkedGroupIds.Contains(g.Id)).ToList();
            
            if (!courseGroups.Any() && t.IncludeUnlinkedCoursesForAllProgramGroups && course.CoursePrograms.Any())
            {
                var progIds = course.CoursePrograms.Select(cp => cp.ProgramId).ToHashSet();
                courseGroups = loadGroups.Where(g => progIds.Contains(g.ProgramId ?? 0)).ToList();
            }

            int courseSessions = course.SessionsPerWeek + course.LabSessionsPerWeek;
            foreach(var g in courseGroups)
            {
                if (groupRequiredSessionsDict.ContainsKey(g.Id))
                    groupRequiredSessionsDict[g.Id] += courseSessions;
            }
        }

        foreach(var group in loadGroups)
        {
            int theoreticalRequired = groupRequiredSessionsDict[group.Id];
            int scheduledForGroup = sessions.Count(s => s.GroupId == group.Id);
            int unscheduledForGroup = unscheduledSessionsRaw.Count(u => u.StudentGroupId == group.Id);
            bool hasGroupAlreadyBusy = unscheduledSessionsRaw.Any(u => u.StudentGroupId == group.Id && u.FailureReasonCode == "GroupAlreadyBusy");
            
            int actualFromRun = scheduledForGroup + unscheduledForGroup;
            int requiredSessions = Math.Max(theoreticalRequired, actualFromRun);
            
            if (requiredSessions > 0 || scheduledForGroup > 0 || unscheduledForGroup > 0)
            {
                if (theoreticalRequired != actualFromRun && actualFromRun > 0 && theoreticalRequired > 0)
                {
                    // Internal diagnostic check: mismatched calculation
                    System.Diagnostics.Debug.WriteLine($"Group required session calculation mismatch for {group.Code}: Theoretical {theoreticalRequired}, Actual {actualFromRun}");
                }

                double loadPercentage = availableGroupSlots > 0 ? (double)requiredSessions / availableGroupSlots * 100 : 0;
                string status = "OK";
                
                if (requiredSessions > availableGroupSlots || hasGroupAlreadyBusy) status = "Over Capacity";
                else if (requiredSessions >= availableGroupSlots * 0.9) status = "Warning";
                else if (scheduledForGroup >= availableGroupSlots * 0.95 && requiredSessions <= availableGroupSlots) status = "Full";

                vm.GroupLoads.Add(new GroupLoadAnalysisVm
                {
                    GroupCode = group.Code,
                    GroupName = group.Name,
                    AvailableSlots = availableGroupSlots,
                    RequiredSessions = requiredSessions,
                    ScheduledSessions = scheduledForGroup,
                    UnscheduledSessions = unscheduledForGroup,
                    LoadPercentage = Math.Round(loadPercentage, 1),
                    Status = status
                });
            }
        }

        vm.LabSubgroups = await _db.TimetableLabSubgroups
            .Include(ls => ls.Course)
            .Include(ls => ls.OriginalStudentGroup)
            .Include(ls => ls.PracticalInstructor)
            .Include(ls => ls.RecommendedRoom)
            .Where(ls => ls.TimetableId == id)
            .AsNoTracking()
            .OrderBy(ls => ls.Course.Code).ThenBy(ls => ls.OriginalStudentGroup.Code).ThenBy(ls => ls.Sequence)
            .ToListAsync();

        return vm;
    }

    private static string ParseConflictType(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes)) return "Conflict";
        var n = notes.ToLowerInvariant();
        if (n.Contains("instructor")) return "Instructor";
        if (n.Contains("room")) return "Room";
        if (n.Contains("group")) return "Group";
        if (n.Contains("capacity")) return "Capacity";
        if (n.Contains("type") || n.Contains("feature")) return "Room Type / Feature";
        return "Conflict";
    }
    private static string SuggestFix(string? notes)
    {
        var t = ParseConflictType(notes);
        return t switch
        {
            "Instructor" => "Reassign instructor or move to a different time slot.",
            "Room" => "Pick another available room or change the time slot.",
            "Group" => "Move one of the conflicting sessions to a free slot for the group.",
            "Capacity" => "Assign a larger room.",
            "Room Type / Feature" => "Pick a room matching the course requirements (Lab/Projector/Computers).",
            _ => "Move the session to a free slot.",
        };
    }

    private record RequiredPair(int CourseId, string CourseCode, string CourseName, int GroupId, string GroupCode, int? InstructorId, string? InstructorName, int Required);
    private async Task<List<RequiredPair>> GetRequiredCourseGroupsAsync(Timetable t)
    {
        var selectedGroupIds = string.IsNullOrWhiteSpace(t.SelectedGroupIds) ? new List<int>() : t.SelectedGroupIds.Split(',').Select(x => int.TryParse(x, out var parsed) ? parsed : 0).Where(x => x > 0).ToList();
        var scopeResult = await _scopeService.GetScopedCoursesAsync(t.ProgramId ?? 0, t.StudyYear ?? 0, t.SemesterId, selectedGroupIds);
        var offerings = scopeResult.CourseOfferings;
        
        var courseIds = offerings.Select(o => o.Course.Id).ToList();
        var pairs = await _db.CourseGroups.AsNoTracking().Include(cg => cg.Group)
            .Where(cg => courseIds.Contains(cg.CourseId)).ToListAsync();
        var result = new List<RequiredPair>();
        foreach (var o in offerings)
        {
            var c = o.Course;
            var groups = pairs.Where(p => p.CourseId == c.Id).ToList();
            if (!groups.Any()) continue;
            foreach (var g in groups)
            {
                var theorySessionsPerWeek = (o.LectureHours + o.TutorialHours) > 0 ? (int)Math.Ceiling((o.LectureHours + o.TutorialHours) / 2.0) : 0;
                var pracSessionsPerWeek = o.PracticalHours > 0 ? (int)Math.Ceiling(o.PracticalHours / 2.0) : 0;
                result.Add(new RequiredPair(c.Id, c.Code, c.NameEn, g.GroupId, g.Group?.Code ?? "", c.AssignedInstructorId, c.AssignedInstructor?.NameEn, Math.Max(0, theorySessionsPerWeek) + Math.Max(0, pracSessionsPerWeek)));
            }
        }
        return result;
    }

    // -------------------- GENERATE --------------------
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(int id, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Web.Services.ISchedulingReadinessService readinessService)
    {
        var ttGuard = await _db.Timetables.FindAsync(id);
        if (ttGuard != null && !CanModifyTimetable(ttGuard)) return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be generated.") });
        var t = await _db.Timetables.FindAsync(id);
        if (t == null) return NotFound();
        if (t.Status == TimetableStatus.Published) { TempData["Error"] = "Unpublish before regenerating."; return RedirectToAction(nameof(Details), new { id }); }
        
        var allowedDays = t.GetAllowedDaysList();
        var allowedTimeSlotIds = string.IsNullOrWhiteSpace(t.AllowedTimeSlotIds) ? new List<int>() : t.AllowedTimeSlotIds.Split(',').Select(x => int.TryParse(x, out var parsed) ? parsed : 0).Where(x => x > 0).ToList();
        var selectedGroupIds = string.IsNullOrWhiteSpace(t.SelectedGroupIds) ? new List<int>() : t.SelectedGroupIds.Split(',').Select(x => int.TryParse(x, out var parsed) ? parsed : 0).Where(x => x > 0).ToList();

        var req = new UniversityTimetablingSystem.Web.ViewModels.CheckReadinessRequest {
            SemesterId = t.SemesterId, ProgramId = t.ProgramId ?? 0, StudyYear = t.StudyYear,
            SelectedGroupIds = selectedGroupIds, AllowedDays = allowedDays.Select(d => d.ToString()).ToList(), AllowedTimeSlotIds = allowedTimeSlotIds,
            AllowUnassignedInstructor = t.AllowUnassignedInstructor, IncludeUnlinkedCoursesForAllProgramGroups = t.IncludeUnlinkedCoursesForAllProgramGroups,
            MaxHoursPerGroupPerDay = t.MaxHoursPerGroupPerDay,
            RespectInstructorAvailability = t.RespectInstructorAvailability
        };
        var readiness = await readinessService.CheckReadinessForCreateAsync(req);
        
        if (!readiness.CanGenerate)
        {
            TempData["Error"] = "Cannot generate timetable. There are critical readiness issues (e.g. courses without linked groups). Please review the readiness check.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Active Timetable Duplicate Guard
        var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
        var hasActive = await _db.Timetables.AnyAsync(existing => 
            existing.Id != t.Id &&
            existing.SemesterId == t.SemesterId && 
            existing.ProgramId == t.ProgramId && 
            existing.StudyYear == t.StudyYear &&
            resourceHoldingStatuses.Contains(existing.Status));
            
        if (hasActive)
        {
            TempData["Error"] = "Cannot generate: An active (Resource-Holding) timetable already exists for this Program, Year, and Semester. Please Archive or Delete it first to avoid global logical overlap.";
            return RedirectToAction(nameof(Details), new { id });
        }
        
        GenerationResult result;
        try
        {
            result = await GenerateInternalAsync(t);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate timetable {TimetableId}", id);
            TempData["Error"] = "Timetable generation failed. Please review the logs and try again.";
            return RedirectToAction(nameof(Details), new { id });
        }
        
        // Detect and save conflicts immediately after generation
        var conflictSummary = await conflictService.RecalculateTimetableConflictsAsync(id);
        
        string conflictMsg = conflictSummary.TotalConflicts > 0 
            ? $" Generated with {conflictSummary.TotalConflicts} conflicts ({conflictSummary.CriticalCount} critical)." 
            : " No conflicts detected.";

        try
        {
            await _audit.LogAsync("Timetables.Generate", "Timetables", "Timetable", t.Id, t.Name,
                $"Generated timetable with {result.Entries.Count} scheduled sessions and {result.Unscheduled} unscheduled sessions. {conflictMsg}",
                null,
                new { t.Id, result.GenerationRunId, TotalScheduled = result.Entries.Count, TotalUnscheduled = result.Unscheduled });
                
            await _actSvc.LogAsync(t.Id, "TimetableGenerated", "Timetable generated", $"Generated timetable with {result.Entries.Count} scheduled sessions and {result.Unscheduled} unscheduled sessions. {conflictMsg}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Activity log failed for timetable generation {TimetableId}", id);
        }

        if (conflictSummary.CriticalCount > 0)
        {
            t.Status = TimetableStatus.NeedsRevision;
            _db.Timetables.Update(t);
            await _db.SaveChangesAsync();

            TempData["Error"] = $"Timetable generated but contains {conflictSummary.CriticalCount} critical global overlaps. Its status was changed to NeedsRevision. Please resolve them.";
            return RedirectToAction(nameof(Details), new { id, tab = "conflicts" });
        }

        TempData["Success"] = result.Unscheduled == 0
            ? "Timetable generated successfully. All sessions were scheduled."
            : $"Timetable generated with {result.Unscheduled} unscheduled sessions. Review the reasons in the Unscheduled Sessions tab.";
        return RedirectToAction(nameof(Details), new { id, tab = result.Unscheduled > 0 ? "unscheduled" : conflictSummary.TotalConflicts > 0 ? "conflicts" : "schedule" });
    }

    private async Task<GenerationResult> GenerateInternalAsync(Timetable t)
    {
        var userIdStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        int? userId = int.TryParse(userIdStr, out var parsedUserId) ? parsedUserId : null;
        var generationRun = new GenerationRun
        {
            TimetableId = t.Id,
            StartedAt = DateTime.UtcNow,
            TriggeredByUserId = userId,
            TriggeredByUsername = User.Identity?.Name,
            GenerationBehavior = t.GenerationBehavior,
            Status = "Running"
        };
        _db.GenerationRuns.Add(generationRun);
        await _db.SaveChangesAsync();

        await using var tx = await _db.Database.BeginTransactionAsync();
        
        var existingEntryIds = await _db.ScheduleEntries.Where(e => e.TimetableId == t.Id).Select(e => e.Id).ToListAsync();
        var oldConflicts = await _db.ScheduleConflicts
            .Where(c => c.TimetableId == t.Id || 
                        (c.FirstScheduleEntryId.HasValue && existingEntryIds.Contains(c.FirstScheduleEntryId.Value)) ||
                        (c.SecondScheduleEntryId.HasValue && existingEntryIds.Contains(c.SecondScheduleEntryId.Value)))
            .ToListAsync();
            
        if (oldConflicts.Any())
        {
            _db.ScheduleConflicts.RemoveRange(oldConflicts);
            await _db.SaveChangesAsync();
        }

        var allExisting = await _db.ScheduleEntries.Where(e => e.TimetableId == t.Id).ToListAsync();
        var allUnscheduled = await _db.UnscheduledSessions.Where(u => u.TimetableId == t.Id).ToListAsync();
        var toKeep = new List<ScheduleEntry>();
        var toDelete = new List<ScheduleEntry>();

        try
        {
            if (t.GenerationBehavior == "RegenerateEverything")
            {
                toDelete.AddRange(allExisting);
            }
            else if (t.GenerationBehavior == "KeepManual")
            {
                toKeep.AddRange(allExisting.Where(e => e.IsManualOverride));
                toDelete.AddRange(allExisting.Where(e => !e.IsManualOverride));
            }
            else // GenerateOnlyMissing (or others)
            {
                toKeep.AddRange(allExisting);
            }

            if (toDelete.Any())
            {
                _db.ScheduleEntries.RemoveRange(toDelete);
            }
            if (allUnscheduled.Any() && t.GenerationBehavior != "GenerateOnlyMissing")
            {
                _db.UnscheduledSessions.RemoveRange(allUnscheduled);
            }
            if (toDelete.Any() || (allUnscheduled.Any() && t.GenerationBehavior != "GenerateOnlyMissing"))
            {
                await _db.SaveChangesAsync();
            }

            var selectedGroupIds = string.IsNullOrWhiteSpace(t.SelectedGroupIds) ? new List<int>() : t.SelectedGroupIds.Split(',').Select(x => int.TryParse(x, out var parsed) ? parsed : 0).Where(x => x > 0).ToList();
            var scopeResult = await _scopeService.GetScopedCoursesAsync(t.ProgramId ?? 0, t.StudyYear ?? 0, t.SemesterId, selectedGroupIds);
            var offerings = scopeResult.CourseOfferings;
            
            _logger.LogInformation("GenerateInternalAsync scope matched: {Summary}", scopeResult.DebugSummary);
        
            var groupsQuery = _db.Groups.Where(g => g.SemesterId == t.SemesterId && g.IsActive && (!t.ProgramId.HasValue || g.ProgramId == t.ProgramId));
            if (t.StudyYear.HasValue && t.StudyYear.Value > 0)
            {
                groupsQuery = groupsQuery.Where(g => g.Year == t.StudyYear.Value);
            }
            var groups = await groupsQuery.ToListAsync();

            var instructors = await _db.Instructors.Where(i => i.IsActive).ToListAsync();
            var rooms = await _db.Rooms.Where(r => r.IsActive).ToListAsync();
            var slots = await _db.TimeSlots.Where(s => s.IsActive).OrderBy(s => s.OrderIndex).ToListAsync();
            var availability = await _db.InstructorAvailability.ToListAsync();
            var labSubgroups = await _db.TimetableLabSubgroups.Where(s => s.TimetableId == t.Id).ToListAsync();

            var allowedDays = t.GetAllowedDaysList();
        
            List<int>? allowedTimeSlotIds = null;
            if (!string.IsNullOrWhiteSpace(t.AllowedTimeSlotIds))
            {
                allowedTimeSlotIds = t.AllowedTimeSlotIds.Split(',').Select(id => int.TryParse(id, out var parsed) ? parsed : 0).Where(id => id > 0).ToList();
            }



            // Global Room Slot Guard Across Resource-Holding Timetables
            var resourceHoldingStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
            var globallyReservedEntries = await _db.ScheduleEntries
                .Include(e => e.Timetable)
                .Include(e => e.TimetableLabSubgroup)
                .Include(e => e.Course)
                .Include(e => e.TimeSlot)
                .Where(e => e.Timetable != null && 
                            e.Timetable.SemesterId == t.SemesterId && 
                            e.TimetableId != t.Id && 
                            resourceHoldingStatuses.Contains(e.Timetable.Status))
                .ToListAsync();

            string FormatGlobalConflict(ScheduleEntry e) => 
                $"Other Timetable: {e.Timetable?.Name} - {(e.Course != null ? e.Course.Code + " " + e.Course.NameEn : "Session")} — {e.Day} {(e.TimeSlot != null ? e.TimeSlot.Name : e.TimeSlotId.ToString())}";

            var globallyReservedRoomSlots = globallyReservedEntries
                .GroupBy(e => $"{e.RoomId}_{(int)e.Day}_{e.TimeSlotId}")
                .ToDictionary(g => g.Key, g => FormatGlobalConflict(g.First()));

            var globallyReservedInstructorSlots = globallyReservedEntries
                .Where(e => e.InstructorId.HasValue)
                .GroupBy(e => $"{e.InstructorId}_{(int)e.Day}_{e.TimeSlotId}")
                .ToDictionary(g => g.Key, g => FormatGlobalConflict(g.First()));

            var globallyReservedGroupSlots = globallyReservedEntries
                .Where(e => e.GroupId > 0 && (!e.IsPractical || e.TimetableLabSubgroupId == null))
                .GroupBy(e => $"{e.GroupId}_{(int)e.Day}_{e.TimeSlotId}")
                .ToDictionary(g => g.Key, g => FormatGlobalConflict(g.First()));

            var globallyReservedSubgroupSlots = globallyReservedEntries
                .Where(e => e.GroupId > 0 && e.IsPractical && e.TimetableLabSubgroupId != null && e.TimetableLabSubgroup != null)
                .GroupBy(e => $"{e.GroupId}_Seq{e.TimetableLabSubgroup!.Sequence}_{(int)e.Day}_{e.TimeSlotId}")
                .ToDictionary(g => g.Key, g => FormatGlobalConflict(g.First()));

            _logger.LogInformation("Generating timetable {TimetableId}. AllowUnassignedInstructor is {AllowUnassignedInstructor}", t.Id, t.AllowUnassignedInstructor);
            
            var result = _scheduler.Generate(new GenerationOptions
            {
                TimetableId = t.Id,
                SemesterId = t.SemesterId,
                ProgramId = t.ProgramId,
                WorkingDays = allowedDays.Count > 0 ? allowedDays : WorkingDays.ToList(),
                AllowedTimeSlotIds = allowedTimeSlotIds,
                SelectedGroupIds = selectedGroupIds,
                MaxHoursPerGroupPerDay = t.MaxHoursPerGroupPerDay > 0 ? t.MaxHoursPerGroupPerDay : 6,
                RespectInstructorAvailability = t.RespectInstructorAvailability,
                RespectRoomCapacity = t.RespectRoomCapacity,
                RespectRoomType = t.RespectRoomType,
                PreferMorningSlots = t.PreferMorningSlots,
                AllowUnassignedInstructor = t.AllowUnassignedInstructor,
                AllowFallbackDepartmentInstructor = t.AllowFallbackDepartmentInstructor,
                IncludeUnlinkedCoursesForAllProgramGroups = t.IncludeUnlinkedCoursesForAllProgramGroups,
                ExistingEntries = toKeep,
                GloballyReservedRoomSlots = globallyReservedRoomSlots,
                GloballyReservedInstructorSlots = globallyReservedInstructorSlots,
                GloballyReservedGroupSlots = globallyReservedGroupSlots,
                GloballyReservedSubgroupSlots = globallyReservedSubgroupSlots,
                LabSubgroups = labSubgroups
            }, offerings, groups, instructors, rooms, slots, availability);

            _db.ScheduleEntries.AddRange(result.Entries);
            _db.UnscheduledSessions.AddRange(result.UnscheduledSessions.Select(u => new UnscheduledSession
            {
                GenerationRunId = generationRun.Id,
                TimetableId = t.Id,
                CourseId = u.CourseId,
                CourseCode = u.CourseCode,
                CourseName = u.CourseName,
                StudentGroupId = u.StudentGroupId,
                StudentGroupCode = u.StudentGroupCode,
                StudentGroupName = u.StudentGroupName,
                TimetableLabSubgroupId = u.TimetableLabSubgroupId,
                TimetableLabSubgroupName = u.TimetableLabSubgroupName,
                InstructorId = u.InstructorId,
                InstructorName = u.InstructorName,
                SessionType = u.SessionType,
                SessionIndex = u.SessionIndex,
                RequiredRoomType = u.RequiredRoomType,
                FailureReasonCode = u.FailureReasonCode,
                FailureReasonTitle = u.FailureReasonTitle,
                FailureReasonDetails = u.FailureReasonDetails,
                TriedDaysCount = u.TriedDaysCount,
                TriedTimeSlotsCount = u.TriedTimeSlotsCount,
                TriedRoomsCount = u.TriedRoomsCount,
                TriedInstructorsCount = u.TriedInstructorsCount,
                CreatedAt = DateTime.UtcNow
            }));

            generationRun.TotalRequiredSessions = result.TotalRequiredSessions + toKeep.Count;
            generationRun.TotalScheduledSessions = result.Entries.Count + toKeep.Count;
            generationRun.TotalUnscheduledSessions = result.UnscheduledSessions.Count;
            generationRun.CompletedAt = DateTime.UtcNow;
            generationRun.Status = result.UnscheduledSessions.Count == 0 ? "Completed" : "CompletedWithUnscheduled";
            result.GenerationRunId = generationRun.Id;

            // ROOT FIX: Set the timetable status to Generated so it acts as Resource-Holding
            t.Status = TimetableStatus.Generated;
            _db.Timetables.Update(t);

            await _db.SaveChangesAsync();

            if (result.Entries.Any(e => e.HasConflict))
            {
                if (userId.HasValue)
                {
                    _db.Notifications.Add(new Notification
                    {
                        UserId = userId.Value,
                        Title = "Timetable Generation Conflicts",
                        Message = $"Timetable '{t.Name}' was generated with {result.Entries.Count(e => e.HasConflict)} conflicts.",
                        IconClass = "bi-exclamation-triangle text-warning",
                        LinkUrl = Url.Action("Details", "Timetables", new { id = t.Id }),
                        CreatedAt = DateTime.UtcNow
                    });
                    await _db.SaveChangesAsync();
                }
            }

            await tx.CommitAsync();

            return result;
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            generationRun.Status = "Failed";
            generationRun.CompletedAt = DateTime.UtcNow;
            generationRun.Notes = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
            _db.GenerationRuns.Update(generationRun);
            await _db.SaveChangesAsync();
            throw;
        }
    }

    // -------------------- PUBLISH / UNPUBLISH / ARCHIVE --------------------
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, 
        [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService,
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permissionService.HasPermissionAsync(uid, "Timetables.PublishApproved"))
        {
            return Forbid();
        }

        var t = await _db.Timetables.Include(x => x.Entries).FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        if (!t.Entries.Any()) { TempData["Error"] = "Generate the schedule before publishing."; return RedirectToAction(nameof(Details), new { id }); }

        var summary = await conflictService.RecalculateTimetableConflictsAsync(id);
        if (summary.PendingCriticalCount > 0 || summary.CriticalCount > 0)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable cannot be published because it contains critical conflicts. Please resolve all critical conflicts first.");
            return RedirectToAction(nameof(Details), new { id, tab = "conflicts" });
        }

        var hasUnscheduled = await _db.UnscheduledSessions.AnyAsync(u => u.TimetableId == id);
        if (hasUnscheduled)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable cannot be published because it has unscheduled sessions. Please schedule or dismiss them first.");
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            await approvalService.PublishApprovedAsync(id, uid);
            TempData["Success"] = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable published successfully.");
        }
        catch (Exception ex)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T(ex.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BulkPublish([FromBody] List<int> ids, 
        [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService,
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permissionService.HasPermissionAsync(uid, "Timetables.PublishApproved"))
        {
            return Forbid();
        }

        if (ids == null || !ids.Any())
            return Json(new { success = false, message = "No timetables selected." });

        var timetables = await _db.Timetables.Include(t => t.Entries).Where(t => ids.Contains(t.Id)).ToListAsync();
        
        if (timetables.Count != ids.Count)
            return Json(new { success = false, message = "Some selected timetables were not found." });

        if (timetables.Any(t => !t.Entries.Any()))
            return Json(new { success = false, message = "One or more timetables have not been generated yet." });

        if (timetables.Any(t => t.Status != TimetableStatus.Approved))
            return Json(new { success = false, message = "All selected timetables must be in Approved status to be published." });

        // 1. Check against DB for existing global conflicts
        foreach (var t in timetables)
        {
            var summary = await conflictService.RecalculateTimetableConflictsAsync(t.Id);
            if (summary.PendingCriticalCount > 0 || summary.CriticalCount > 0)
            {
                return Json(new { success = false, message = $"Timetable '{t.Name}' has critical global overlaps. Bulk Publish aborted." });
            }
            
            var hasUnscheduled = await _db.UnscheduledSessions.AnyAsync(u => u.TimetableId == t.Id);
            if (hasUnscheduled)
            {
                return Json(new { success = false, message = $"Timetable '{t.Name}' has unscheduled sessions. Bulk Publish aborted." });
            }
        }

        // 2. Cross-check among the batch itself (Simplified check to ensure no duplicates in the batch)
        var allEntries = timetables.SelectMany(t => t.Entries).ToList();
        
        var roomDoubleBooking = allEntries.Where(e => e.RoomId > 0).GroupBy(e => new { e.RoomId, e.Day, e.TimeSlotId }).FirstOrDefault(g => g.Count() > 1);
        if (roomDoubleBooking != null) return Json(new { success = false, message = $"Batch contains a room double booking for Room ID {roomDoubleBooking.Key.RoomId}. Bulk Publish aborted." });

        var instDoubleBooking = allEntries.Where(e => e.InstructorId.HasValue).GroupBy(e => new { e.InstructorId, e.Day, e.TimeSlotId }).FirstOrDefault(g => g.Count() > 1);
        if (instDoubleBooking != null) return Json(new { success = false, message = $"Batch contains an instructor double booking for Instructor ID {instDoubleBooking.Key.InstructorId}. Bulk Publish aborted." });

        // 3. All-or-Nothing publish
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            foreach (var t in timetables)
            {
                await approvalService.PublishApprovedAsync(t.Id, uid);
            }
            await tx.CommitAsync();
            return Json(new { success = true, message = $"{timetables.Count} timetables published successfully." });
        }
        catch (Exception)
        {
            await tx.RollbackAsync();
            return Json(new { success = false, message = "Failed to publish one or more timetables. Please review their approval status and try again." });
        }
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unpublish(int id)
    {
        var t = await _db.Timetables.FindAsync(id); if (t == null) return NotFound();
        t.Status = TimetableStatus.Draft;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Timetables.Unpublish", "Timetables", "Timetable", t.Id, t.Name, $"Unpublished timetable {t.Name}");
        TempData["Success"] = "Timetable unpublished.";
        return RedirectToAction(nameof(Details), new { id });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var t = await _db.Timetables.FindAsync(id); if (t == null) return NotFound();
        t.Status = TimetableStatus.Archived;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Timetables.Archive", "Timetables", "Timetable", t.Id, t.Name, $"Archived timetable {t.Name}");
        TempData["Success"] = "Timetable archived.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> GetDeletionSummary(int id)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid)) return Forbid();

        var user = await _db.Users.FindAsync(uid);
        if (user == null || user.Role != UserRole.SystemAdministrator) return Forbid();

        var summary = await _deletionService.GetDeletionSummaryAsync(id);
        return Json(summary);
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePermanently(int id)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid)) return Forbid();

        var user = await _db.Users.FindAsync(uid);
        if (user == null || user.Role != UserRole.SystemAdministrator) return Forbid();

        var success = await _deletionService.DeleteTimetablePermanentlyAsync(id, uidStr);
        if (success)
        {
            TempData["Success"] = "Timetable and all its associated records were permanently deleted.";
        }
        else
        {
            TempData["Error"] = "Failed to permanently delete the timetable. Please check the logs.";
        }

        return RedirectToAction(nameof(Index));
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicate(int id)
    {
        var t = await _db.Timetables.Include(x => x.Entries).FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        var copy = new Timetable
        {
            Name = t.Name + " (Copy)", SemesterId = t.SemesterId,
            ProgramId = t.ProgramId, StudyYear = t.StudyYear,
            SelectedGroupIds = t.SelectedGroupIds, AllowedDays = t.AllowedDays,
            AllowedTimeSlotIds = t.AllowedTimeSlotIds,
            Notes = t.Notes, Status = t.Entries.Any() ? TimetableStatus.Generated : TimetableStatus.Draft, CreatedAt = DateTime.UtcNow
        };
        _db.Timetables.Add(copy);
        await _db.SaveChangesAsync();
        foreach (var e in t.Entries)
        {
            _db.ScheduleEntries.Add(new ScheduleEntry
            {
                TimetableId = copy.Id, CourseId = e.CourseId, InstructorId = e.InstructorId,
                RoomId = e.RoomId, GroupId = e.GroupId, TimeSlotId = e.TimeSlotId, Day = e.Day,
                DurationMinutes = e.DurationMinutes > 0 ? e.DurationMinutes : 90,
                IsPractical = e.IsPractical,
                Notes = e.Notes,
                HasConflict = e.HasConflict, ConflictNotes = e.ConflictNotes,
            });
        }
        await _db.SaveChangesAsync();
        await _audit.LogCreateAsync("Timetables", "Timetable", copy.Id, copy.Name, $"Duplicated timetable {t.Name} into {copy.Name}", new { copy.Name, copy.SemesterId });
        TempData["Success"] = "Timetable duplicated.";
        return RedirectToAction(nameof(Details), new { id = copy.Id });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await _db.Timetables.FindAsync(id); if (t == null) return NotFound();
        if (t.Status == TimetableStatus.Published) { TempData["Error"] = "Unpublish before deleting."; return RedirectToAction(nameof(Index)); }
        var oldValues = new { t.Name, t.SemesterId, t.ProgramId, t.Status };
        
        // Explicitly remove dependent records to avoid FK constraint conflicts
        var unscheduled = await _db.UnscheduledSessions.Where(u => u.TimetableId == id).ToListAsync();
        if (unscheduled.Any()) _db.UnscheduledSessions.RemoveRange(unscheduled);
        
        var runs = await _db.GenerationRuns.Where(r => r.TimetableId == id).ToListAsync();
        if (runs.Any()) _db.GenerationRuns.RemoveRange(runs);

        var approvalReqs = await _db.TimetableApprovalRequests.Where(a => a.TimetableId == id).ToListAsync();
        if (approvalReqs.Any()) _db.TimetableApprovalRequests.RemoveRange(approvalReqs);

        var conflicts = await _db.ScheduleConflicts.Where(c => c.TimetableId == id).ToListAsync();
        if (conflicts.Any()) _db.ScheduleConflicts.RemoveRange(conflicts);

        var entries = await _db.ScheduleEntries.Where(e => e.TimetableId == id).ToListAsync();
        if (entries.Any()) _db.ScheduleEntries.RemoveRange(entries);

        _db.Timetables.Remove(t); 
        await _db.SaveChangesAsync();
        await _audit.LogDeleteAsync("Timetables", "Timetable", id, t.Name, $"Deleted timetable {t.Name}", oldValues);
        TempData["Success"] = "Timetable deleted.";
        return RedirectToAction(nameof(Index));
    }

    // -------------------- SESSIONS CRUD --------------------
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSession(SessionFormVm m)
    {
        var ttGuard = await _db.Timetables.FindAsync(m.TimetableId);
        if (ttGuard != null && !CanModifyTimetable(ttGuard)) return Json(new { success = false, blocked = true, issues = new[] { new { message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be edited.") } } });
        if (!ModelState.IsValid) return Json(new { success = false, blocked = true, issues = new[] { new { message = "Please fill all required fields." } } });
        
        var t = await _db.Timetables.FindAsync(m.TimetableId); 
        if (t == null) return NotFound();

        if (m.UnscheduledSessionId.HasValue && m.UnscheduledSessionId.Value > 0)
        {
            var unscheduledExists = await _db.UnscheduledSessions.AnyAsync(u => u.Id == m.UnscheduledSessionId.Value);
            if (!unscheduledExists)
            {
                return Json(new { success = false, blocked = true, issues = new[] { new { message = "This unscheduled session appears to have already been scheduled or no longer exists." } } });
            }
        }

        int? labSubgroupIdToSave = null;
        var course = await _db.Courses.FindAsync(m.CourseId);
        // For AddSession, we rely on course type to determine if it's practical. Or if the user submitted a valid lab subgroup, we double check it.
        bool isPractical = (course != null && (course.Type == CourseType.Practical || (course.Type == CourseType.Both && m.SessionType == CourseType.Practical))) || m.TimetableLabSubgroupId != null;
        
        if (!isPractical)
        {
            m.TimetableLabSubgroupId = null;
        }
        else
        {
            var hasAvailable = await _db.TimetableLabSubgroups.AnyAsync(s => s.TimetableId == m.TimetableId && s.CourseId == m.CourseId && s.OriginalStudentGroupId == m.GroupId);
            if (hasAvailable)
            {
                if (!m.TimetableLabSubgroupId.HasValue)
                {
                    return Json(new { success = false, blocked = true, issues = new[] { new { message = "A lab subgroup must be selected for this practical session." } } });
                }
                var isValid = await _db.TimetableLabSubgroups.AnyAsync(s => s.Id == m.TimetableLabSubgroupId.Value && s.TimetableId == m.TimetableId && s.CourseId == m.CourseId && s.OriginalStudentGroupId == m.GroupId);
                if (!isValid)
                {
                    return Json(new { success = false, blocked = true, issues = new[] { new { message = "Invalid lab subgroup selection for this timetable session." } } });
                }
                labSubgroupIdToSave = m.TimetableLabSubgroupId.Value;
            }
            else
            {
                labSubgroupIdToSave = m.TimetableLabSubgroupId; // Legacy
            }
        }
        m.TimetableLabSubgroupId = labSubgroupIdToSave;

        var validationResult = await _manualValidationService.ValidateSessionAsync(m);
        
        if (validationResult.HasCriticalConflicts)
        {
            try { await _audit.LogAsync("Timetables.ManualEditBlocked", "Timetables", "Timetable", m.TimetableId, t.Name, $"Blocked manual add session due to critical conflicts"); } catch {}
            return Json(new { success = false, blocked = true, issues = validationResult.Issues, suggestedRooms = validationResult.SuggestedRooms });
        }

        // Validate maximum sessions
        course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == m.CourseId);
        if (course != null)
        {
            var maxAllowed = Math.Max(0, course.SessionsPerWeek) + Math.Max(0, course.LabSessionsPerWeek);
            var currentCount = await _db.ScheduleEntries.CountAsync(e => e.TimetableId == m.TimetableId && e.CourseId == m.CourseId && e.GroupId == m.GroupId);
            if (currentCount >= maxAllowed && maxAllowed > 0)
            {
                if (m.UnscheduledSessionId.HasValue && m.UnscheduledSessionId.Value > 0)
                {
                    return Json(new { success = false, blocked = true, issues = new[] { new { message = "This unscheduled session appears to have already been scheduled." } } });
                }
                return Json(new { success = false, blocked = true, issues = new[] { new { message = $"Cannot add session. The maximum allowed sessions ({maxAllowed}) for {course.Code} have already been scheduled for this group." } } });
            }
        }

        var entry = new ScheduleEntry
        {
            TimetableId = m.TimetableId, CourseId = m.CourseId, GroupId = m.GroupId,
            TimetableLabSubgroupId = labSubgroupIdToSave,
            InstructorId = m.InstructorId, RoomId = m.RoomId, TimeSlotId = m.TimeSlotId, Day = m.Day,
            DurationMinutes = m.ParsedDurationMinutes > 0 ? m.ParsedDurationMinutes : 120,
            Notes = m.Notes,
            HasConflict = !validationResult.IsValid, 
            ConflictNotes = validationResult.IsValid ? null : string.Join("; ", validationResult.Issues.Select(x => x.Message)),
            IsManualOverride = true
        };
        
        _db.ScheduleEntries.Add(entry);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Timetables.AddSession", "Timetables", "Timetable", m.TimetableId, t.Name, $"Added a session manually to timetable {t.Name}");

        var cCode = course?.Code ?? m.CourseId.ToString();
        string addDesc = $"Added Session: Course {cCode}, Group ID {m.GroupId}, Day {m.Day}, Room ID {m.RoomId}, TimeSlot ID {m.TimeSlotId}";
        if (m.TimetableLabSubgroupId.HasValue) addDesc += $", Subgroup ID {m.TimetableLabSubgroupId.Value}";
        await _actSvc.LogAsync(m.TimetableId, "ManualSessionAdded", "Manual session added", addDesc);

        if (m.UnscheduledSessionId.HasValue && m.UnscheduledSessionId.Value > 0)
        {
            var unscheduled = await _db.UnscheduledSessions.FindAsync(m.UnscheduledSessionId.Value);
            if (unscheduled != null)
            {
                _db.UnscheduledSessions.Remove(unscheduled);
                await _db.SaveChangesAsync();
                await _audit.LogAsync("Timetables.ScheduleUnscheduledSession", "Timetables", "Timetable", m.TimetableId, t.Name, $"Scheduled unscheduled session {m.UnscheduledSessionId.Value} into entry {entry.Id}");
                await _actSvc.LogAsync(m.TimetableId, "UnscheduledSessionManuallyScheduled", "Unscheduled session scheduled", $"Unscheduled session {m.UnscheduledSessionId.Value} was manually scheduled.");
            }
        }
        
        TempData[validationResult.IsValid ? "Success" : "Warning"] = validationResult.IsValid ? "Session added." : "Session added with warnings.";
        
        var conflictSvc = HttpContext.RequestServices.GetRequiredService<UniversityTimetablingSystem.Web.Services.IScheduleConflictService>();
        await conflictSvc.RecalculateTimetableConflictsAsync(m.TimetableId);

        return Json(new { success = true, warnings = validationResult.Issues });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSession(SessionFormVm m)
    {
        var ttGuard = await _db.Timetables.FindAsync(m.TimetableId);
        if (ttGuard != null && !CanModifyTimetable(ttGuard)) return Json(new { success = false, blocked = true, issues = new[] { new { message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be edited.") } } });
        if (m.Id == null || !ModelState.IsValid) return Json(new { success = false, blocked = true, issues = new[] { new { message = "Invalid edit." } } });
        var entry = await _db.ScheduleEntries.FindAsync(m.Id.Value);
        if (entry == null || entry.TimetableId != m.TimetableId) return NotFound();

        // Determine if session is practical
        var course = await _db.Courses.FindAsync(m.CourseId);
        bool isPractical = entry.IsPractical || entry.TimetableLabSubgroupId != null || 
            (course != null && (course.Type == CourseType.Practical || (course.Type == CourseType.Both && m.SessionType == CourseType.Practical)));

        if (!isPractical)
        {
            m.TimetableLabSubgroupId = null;
        }
        else
        {
            var hasAvailable = await _db.TimetableLabSubgroups.AnyAsync(s => s.TimetableId == m.TimetableId && s.CourseId == m.CourseId && s.OriginalStudentGroupId == m.GroupId);
            if (hasAvailable)
            {
                if (!m.TimetableLabSubgroupId.HasValue)
                {
                    return Json(new { success = false, blocked = true, issues = new[] { new { message = "A lab subgroup must be selected for this practical session." } } });
                }
                var isValid = await _db.TimetableLabSubgroups.AnyAsync(s => s.Id == m.TimetableLabSubgroupId.Value && s.TimetableId == m.TimetableId && s.CourseId == m.CourseId && s.OriginalStudentGroupId == m.GroupId);
                if (!isValid)
                {
                    return Json(new { success = false, blocked = true, issues = new[] { new { message = "Invalid lab subgroup selection for this timetable session." } } });
                }
            }
            else
            {
                // Legacy support
                m.TimetableLabSubgroupId = entry.TimetableLabSubgroupId;
            }
        }
        var t = await _db.Timetables.FindAsync(m.TimetableId);

        var validationResult = await _manualValidationService.ValidateSessionAsync(m);
        if (validationResult.HasCriticalConflicts)
        {
            try { await _audit.LogAsync("Timetables.ManualEditBlocked", "Timetables", "Timetable", m.TimetableId, t?.Name, $"Blocked manual edit session due to critical conflicts"); } catch {}
            return Json(new { success = false, blocked = true, issues = validationResult.Issues, suggestedRooms = validationResult.SuggestedRooms });
        }

        var oldDesc = $"Day: {entry.Day}, TimeSlot ID: {entry.TimeSlotId}, Room ID: {entry.RoomId}, Instructor ID: {entry.InstructorId}, Group ID: {entry.GroupId}, Subgroup ID: {entry.TimetableLabSubgroupId}";
        
        entry.CourseId = m.CourseId; entry.GroupId = m.GroupId; entry.InstructorId = m.InstructorId;
        entry.RoomId = m.RoomId; entry.TimeSlotId = m.TimeSlotId; entry.Day = m.Day;
        entry.TimetableLabSubgroupId = m.TimetableLabSubgroupId;
        entry.DurationMinutes = m.ParsedDurationMinutes > 0 ? m.ParsedDurationMinutes : 120;
        entry.Notes = m.Notes;
        entry.HasConflict = !validationResult.IsValid; 
        entry.ConflictNotes = validationResult.IsValid ? null : string.Join("; ", validationResult.Issues.Select(x => x.Message));
        
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Timetables.EditSession", "Timetables", "Timetable", m.TimetableId, t?.Name, $"Edited a session manually in timetable {t?.Name}");
        
        var newDesc = $"Day: {m.Day}, TimeSlot ID: {m.TimeSlotId}, Room ID: {m.RoomId}, Instructor ID: {m.InstructorId}, Group ID: {m.GroupId}, Subgroup ID: {m.TimetableLabSubgroupId}";
        await _actSvc.LogAsync(m.TimetableId, "ManualSessionEdited", "Manual session edited", $"A session was manually updated for course ID {m.CourseId}.", oldDesc, newDesc);
        
        TempData[validationResult.IsValid ? "Success" : "Warning"] = validationResult.IsValid ? "Session updated." : "Session updated with warnings.";
        
        var conflictSvc = HttpContext.RequestServices.GetRequiredService<UniversityTimetablingSystem.Web.Services.IScheduleConflictService>();
        await conflictSvc.RecalculateTimetableConflictsAsync(m.TimetableId);

        return Json(new { success = true, warnings = validationResult.Issues });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSession(int sessionId, int timetableId)
    {
        var ttGuard = await _db.Timetables.FindAsync(timetableId);
        if (ttGuard == null) return NotFound();
        if (!CanModifyTimetable(ttGuard)) return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be edited.") });
        var e = await _db.ScheduleEntries.FindAsync(sessionId);
        if (e == null || e.TimetableId != timetableId) return NotFound();
        
        var delDesc = $"Deleted Session: Course ID {e.CourseId}, Group ID {e.GroupId}, Room ID {e.RoomId}, Day {e.Day}, TimeSlot ID {e.TimeSlotId}";
        if (e.TimetableLabSubgroupId.HasValue) delDesc += $", Subgroup ID {e.TimetableLabSubgroupId.Value}";
        
        _db.ScheduleEntries.Remove(e);
        await _db.SaveChangesAsync();
        var t = await _db.Timetables.FindAsync(timetableId);
        await _audit.LogAsync("Timetables.DeleteSession", "Timetables", "Timetable", timetableId, t?.Name, $"Deleted a session manually from timetable {t?.Name}");
        
        await _actSvc.LogAsync(timetableId, "ManualSessionDeleted", "Manual session deleted", delDesc);
        
        var conflictSvc = HttpContext.RequestServices.GetRequiredService<UniversityTimetablingSystem.Web.Services.IScheduleConflictService>();
        await conflictSvc.RecalculateTimetableConflictsAsync(timetableId);

        TempData["Success"] = "Session removed.";
        return RedirectToAction(nameof(Details), new { id = timetableId, edit = true });
    }

    private async Task<(bool conflict, string? notes)> CheckConflictAsync(SessionFormVm m, int? excludeId)
    {
        var others = await _db.ScheduleEntries.AsNoTracking()
            .Where(e => e.TimetableId == m.TimetableId && e.Day == m.Day && e.TimeSlotId == m.TimeSlotId && (excludeId == null || e.Id != excludeId))
            .ToListAsync();
        var notes = new List<string>();
        if (others.Any(o => o.RoomId == m.RoomId)) notes.Add("Room conflict in this slot.");
        if (others.Any(o => o.InstructorId == m.InstructorId)) notes.Add("Instructor conflict in this slot.");
        if (others.Any(o => o.GroupId == m.GroupId)) notes.Add("Group conflict in this slot.");
        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == m.RoomId);
        var group = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == m.GroupId);
        if (room != null && group != null && group.StudentsCount > room.Capacity && room.Capacity > 0)
            notes.Add($"Capacity issue: room ({room.Capacity}) < group ({group.StudentsCount}).");
        var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == m.CourseId);
        if (course != null && room != null)
        {
            var expectedType = m.SessionType == CourseType.Theory ? course.TheoryRoomType : course.PracticalRoomType;
            bool isManualLab = room.Type == RoomType.Lab || room.Type == RoomType.ComputerLab || (course.PracticalRoomType.HasValue && room.Type == course.PracticalRoomType.Value);
            if (expectedType.HasValue && !UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.IsCompatibleRoomType(expectedType.Value, room.Type, m.SessionType == CourseType.Practical))
            {
                notes.Add($"Room type mismatch (needs {expectedType.Value}).");
            }
        }
        if (course?.RequiresProjector == true && room?.HasProjector == false) notes.Add("Missing projector.");
        if (course?.RequiresComputers == true && room?.HasComputers == false) notes.Add("Missing computers.");
        return (notes.Count > 0, notes.Count > 0 ? string.Join(" ", notes) : null);
    }

    // -------------------- PRINT --------------------
    [HttpGet]
    public async Task<IActionResult> Print(
        int id, 
        string scope = "Full", 
        string sessionType = "All", 
        int? programId = null, 
        int? studyYear = null, 
        int? groupId = null, 
        int? instructorId = null, 
        int? roomId = null,
        bool showHeader = true, 
        bool showFooter = true, 
        bool showPrintedBy = true, 
        bool showStatus = true, 
        bool showConflictWarning = true, 
        bool showHolidays = true,
        bool showLegend = true,
        bool showGroup = true,
        bool showRoom = true,
        bool showInstructor = true,
        bool showPrintDate = true,
        bool showSignature = false,
        string orientation = "Landscape",
        string size = "A4",
        string density = "Compact",
        string colorMode = "Color",
        string pageBreak = "Continuous",
        bool fitToPage = true,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService? permSvc = null,
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService? approvalSvc = null)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || permSvc == null || !await permSvc.HasPermissionAsync(uid, "Timetables.Print")) 
            return Forbid();

        var vm = await BuildDetailsAsync(id);
        if (vm == null) return NotFound();

        // 1. Filter sessions according to Scope
        IEnumerable<TimetableSessionVm> filteredSessions = vm.Sessions;

        if (string.Equals(scope, "Program", StringComparison.OrdinalIgnoreCase))
        {
            if (programId.HasValue)
                filteredSessions = filteredSessions.Where(s => s.ProgramId == programId);
        }
        else if (string.Equals(scope, "StudyYear", StringComparison.OrdinalIgnoreCase))
        {
            if (programId.HasValue)
                filteredSessions = filteredSessions.Where(s => s.ProgramId == programId);
            if (studyYear.HasValue)
            {
                var groupIdsWithYear = await _db.Groups.AsNoTracking()
                    .Where(g => g.SemesterId == vm.Timetable.SemesterId && g.Year == studyYear.Value)
                    .Select(g => g.Id)
                    .ToListAsync();
                filteredSessions = filteredSessions.Where(s => groupIdsWithYear.Contains(s.GroupId));
            }
        }
        else if (string.Equals(scope, "Group", StringComparison.OrdinalIgnoreCase))
        {
            if (groupId.HasValue)
                filteredSessions = filteredSessions.Where(s => s.GroupId == groupId);
        }
        else if (string.Equals(scope, "Instructor", StringComparison.OrdinalIgnoreCase))
        {
            if (instructorId.HasValue)
                filteredSessions = filteredSessions.Where(s => s.InstructorId == instructorId);
        }
        else if (string.Equals(scope, "Room", StringComparison.OrdinalIgnoreCase))
        {
            if (roomId.HasValue)
                filteredSessions = filteredSessions.Where(s => s.RoomId == roomId);
        }

        // 2. Filter sessions according to SessionType
        if (string.Equals(sessionType, "Theory", StringComparison.OrdinalIgnoreCase))
        {
            filteredSessions = filteredSessions.Where(s => s.SessionType == CourseType.Theory);
        }
        else if (string.Equals(sessionType, "Practical", StringComparison.OrdinalIgnoreCase))
        {
            filteredSessions = filteredSessions.Where(s => s.SessionType == CourseType.Practical);
        }

        vm.Sessions = filteredSessions.ToList();

        // 3. Identify if any sessions are on Holidays (non-allowed days)
        var allowedDays = vm.Timetable.GetAllowedDaysList();
        bool hasHolidaysSessions = vm.Sessions.Any(s => allowedDays.Count > 0 && !allowedDays.Contains(s.Day));
        ViewBag.HasHolidaysSessions = hasHolidaysSessions;

        // 4. Pass print options to view
        ViewBag.Scope = scope;
        ViewBag.SessionType = sessionType;
        ViewBag.ShowHeader = showHeader;
        ViewBag.ShowFooter = showFooter;
        ViewBag.ShowPrintedBy = showPrintedBy;
        ViewBag.ShowStatus = showStatus;
        ViewBag.ShowConflictWarning = showConflictWarning;
        ViewBag.ShowHolidays = showHolidays;
        ViewBag.PrintedBy = User.Identity?.Name ?? "Admin";
        
        ViewBag.ShowLegend = showLegend;
        ViewBag.ShowGroup = showGroup;
        ViewBag.ShowRoom = showRoom;
        ViewBag.ShowInstructor = showInstructor;
        ViewBag.ShowPrintDate = showPrintDate;
        ViewBag.ShowSignature = showSignature;
        ViewBag.Orientation = orientation;
        ViewBag.Size = size;
        ViewBag.Density = density;
        ViewBag.ColorMode = colorMode;
        ViewBag.PageBreak = pageBreak;
        ViewBag.FitToPage = fitToPage;

        // Pass filter details names for header
        if (string.Equals(scope, "Program", StringComparison.OrdinalIgnoreCase) && programId.HasValue)
        {
            var p = await _db.Programs.FindAsync(programId);
            ViewBag.ScopeName = L.Lang() == "ar" ? p?.NameAr : p?.NameEn;
        }
        else if (string.Equals(scope, "StudyYear", StringComparison.OrdinalIgnoreCase) && studyYear.HasValue)
        {
            var p = await _db.Programs.FindAsync(programId);
            var progName = L.Lang() == "ar" ? p?.NameAr : p?.NameEn;
            ViewBag.ScopeName = L.Lang() == "ar" ? $"{progName} - السنة {studyYear}" : $"{progName} - Year {studyYear}";
        }
        else if (string.Equals(scope, "Group", StringComparison.OrdinalIgnoreCase) && groupId.HasValue)
        {
            var g = await _db.Groups.FindAsync(groupId);
            ViewBag.ScopeName = g?.Code;
        }
        else if (string.Equals(scope, "Instructor", StringComparison.OrdinalIgnoreCase) && instructorId.HasValue)
        {
            var inst = await _db.Instructors.FindAsync(instructorId);
            ViewBag.ScopeName = L.Lang() == "ar" ? inst?.NameAr : inst?.NameEn;
        }
        else if (string.Equals(scope, "Room", StringComparison.OrdinalIgnoreCase) && roomId.HasValue)
        {
            var r = await _db.Rooms.FindAsync(roomId);
            ViewBag.ScopeName = r?.Code;
        }

        // 5. Build Approval Footer
        if (approvalSvc != null)
        {
            var activeReq = await approvalSvc.GetActiveRequestAsync(id);
            if (activeReq == null && vm.Timetable.Status == Domain.Enums.TimetableStatus.Published)
            {
                var history = await approvalSvc.GetApprovalHistoryAsync(id);
                activeReq = history.OrderByDescending(x => x.SubmissionNumber).FirstOrDefault(x => x.Status == Domain.Enums.ApprovalRequestStatus.Approved);
                if (activeReq == null)
                    activeReq = history.OrderByDescending(x => x.SubmissionNumber).FirstOrDefault();
            }

            var roles = new[] { 
                new { Key = "HeadOfDepartment", Name = "Head of Department", NameAr = "رئيس القسم" },
                new { Key = "QualityOfficer", Name = "Quality Officer", NameAr = "مسؤول الجودة" },
                new { Key = "DeanOfFaculty", Name = "Dean of the Faculty", NameAr = "عميد الكلية" }
            };

            foreach (var r in roles)
            {
                var dec = activeReq?.Decisions.FirstOrDefault(d => d.RequiredRoleKey.ToString() == r.Key);
                var isApproved = dec?.Decision == Domain.Enums.ApprovalDecisionStatus.Approved;
                var isRejected = dec?.Decision == Domain.Enums.ApprovalDecisionStatus.Rejected;
                var isPending = dec?.Decision == Domain.Enums.ApprovalDecisionStatus.Pending;
                var isWaiting = dec?.Decision == Domain.Enums.ApprovalDecisionStatus.Waiting;
                
                var item = new ViewModels.ApprovalFooterItemVm
                {
                    RoleKey = r.Key,
                    RoleName = L.Lang() == "ar" ? r.NameAr : r.Name,
                    DecisionStatus = dec?.Decision.ToString() ?? "Pending",
                    ApproverName = dec?.ApproverUserId?.ToString() ?? "--",
                    DecidedAt = dec?.DecidedAt,
                    Comment = dec?.Comment,
                    BadgeCssClass = isApproved ? "badge bg-success text-white" :
                                    isRejected ? "badge bg-danger text-white" :
                                    isWaiting ? "badge bg-light text-secondary border border-secondary" :
                                    "badge bg-warning text-dark",
                    DisplayText = isApproved ? (L.Lang() == "ar" ? "تم الاعتماد" : "Approved") :
                                  isRejected ? (L.Lang() == "ar" ? "مرفوض" : "Rejected") :
                                  isWaiting ? (L.Lang() == "ar" ? "في الانتظار" : "Waiting") :
                                  (L.Lang() == "ar" ? "قيد الانتظار" : "Pending")
                };
                
                if (activeReq == null) {
                    item.DecisionStatus = "Pending";
                    item.DisplayText = L.Lang() == "ar" ? "لم يعتمد بعد" : "Not Approved";
                    item.BadgeCssClass = "badge bg-warning text-dark";
                }
                
                if (dec != null && dec.ApproverUserId.HasValue)
                {
                    var user = await _db.Users.FindAsync(dec.ApproverUserId.Value);
                    if (user != null)
                        item.ApproverName = user.FullName;
                }

                vm.PrintApprovalFooter.Add(item);
            }

            vm.ShowPrintApprovalAlert = vm.PrintApprovalFooter.Any(x => x.DecisionStatus == "Pending" || x.DecisionStatus == "Waiting" || x.DecisionStatus == "Rejected");
        }

        // 6. Add audit log
        await _audit.LogAsync("Timetables.Print", "Timetables", "Timetable", id, vm.Timetable.Name, 
            $"Generated print view for timetable '{vm.Timetable.Name}' (Scope: {scope}, SessionType: {sessionType})");

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> PrintOptions(int id, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "Timetables.Print")) 
            return Forbid();

        var t = await _db.Timetables.FindAsync(id);
        if (t == null) return NotFound();

        var entries = await _db.ScheduleEntries
            .Include(e => e.Group)
            .Where(e => e.TimetableId == id)
            .ToListAsync();

        var usedProgramIds = entries.Where(e => e.Group != null && e.Group.ProgramId.HasValue)
            .Select(e => e.Group!.ProgramId!.Value).Distinct().ToList();
        if (t.ProgramId.HasValue && !usedProgramIds.Contains(t.ProgramId.Value)) {
            usedProgramIds.Add(t.ProgramId.Value);
        }

        var programs = await _db.Programs.Where(p => p.IsActive && usedProgramIds.Contains(p.Id))
            .OrderBy(p => p.NameEn)
            .Select(p => new { id = p.Id, nameEn = p.NameEn, nameAr = p.NameAr, durationYears = p.DurationYears })
            .ToListAsync();

        var usedInstructorIds = entries.Where(e => e.InstructorId.HasValue).Select(e => e.InstructorId.Value).Distinct().ToList();
        var instructorsList = await _db.Instructors.Where(i => i.IsActive && usedInstructorIds.Contains(i.Id))
            .OrderBy(i => i.NameEn)
            .Select(i => new { id = i.Id.ToString(), nameEn = i.NameEn, nameAr = i.NameAr })
            .ToListAsync();
            
        if (entries.Any(e => e.InstructorId == null)) {
            // Add TBA
            instructorsList.Insert(0, new { id = "null", nameEn = "TBA / Unassigned", nameAr = "غير مسند" });
        }

        var usedRoomIds = entries.Where(e => e.RoomId > 0).Select(e => e.RoomId).Distinct().ToList();
        var rooms = await _db.Rooms.Where(r => r.IsActive && usedRoomIds.Contains(r.Id))
            .OrderBy(r => r.Code)
            .Select(r => new { id = r.Id.ToString(), code = r.Code, name = r.Name })
            .ToListAsync();

        var usedGroupIds = entries.Where(e => e.GroupId > 0).Select(e => e.GroupId).Distinct().ToList();
        var groups = await _db.Groups.Where(g => g.IsActive && usedGroupIds.Contains(g.Id))
            .OrderBy(g => g.Code)
            .Select(g => new { id = g.Id, code = g.Code, name = g.Name, programId = g.ProgramId, year = g.Year })
            .ToListAsync();

        return Json(new { programs, instructors = instructorsList, rooms, groups, t.ProgramId });
    }

    // -------------------- EXPORT --------------------
    public async Task<IActionResult> ExportCsv(int id)
    {
        var vm = await BuildDetailsAsync(id);
        if (vm == null) return NotFound();
        var sb = new StringBuilder();
        sb.AppendLine("Day,Time,Course Code,Course Name,Group,Instructor,Room,Type,Duration (min),Conflict");
        foreach (var s in vm.Sessions.OrderBy(x => x.Day).ThenBy(x => x.TimeSlotId))
            sb.AppendLine($"{s.Day},\"{s.TimeSlotDisplay}\",\"{s.CourseCode}\",\"{s.CourseName}\",\"{s.GroupCode}\",\"{s.InstructorName}\",\"{s.RoomCode}\",{s.SessionType},{s.DurationMinutes},{(s.HasConflict ? "Yes" : "No")}");
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"timetable_{vm.Timetable.Id}.csv");
    }

    public IActionResult ExportPdf(int id) { TempData["Error"] = "PDF export not configured. Use Print → Save as PDF from the browser dialog."; return RedirectToAction(nameof(Print), new { id }); }

    // -------------------- HELPERS --------------------
    private async Task LoadSemesters()
    {
        var sem = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.IsCurrent).ThenByDescending(s => s.StartDate).ToListAsync();
        ViewBag.Semesters = new SelectList(sem, "Id", "NameEn");
        var prg = await _db.Programs.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.NameEn).ToListAsync();
        ViewBag.Programs = new SelectList(prg, "Id", "NameEn");
    }

    // -------------------- CONFLICT RESOLVER --------------------
    
    [HttpGet]
    public async Task<IActionResult> Conflicts([FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "Timetables.ViewConflicts")) return Forbid();

        var items = await conflictService.GetTimetablesWithConflictsAsync();
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DetectConflicts(int id, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "Timetables.DetectConflicts")) return Forbid();

        await conflictService.RecalculateTimetableConflictsAsync(id);
        TempData["Success"] = "Conflicts re-checked successfully.";
        return RedirectToAction(nameof(Details), new { id, tab = "conflicts" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecalculateConflicts(int id, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "Timetables.DetectConflicts")) return Forbid();

        // The cleaning logic will be inside DetectAndSaveConflictsAsync itself as requested.
        await conflictService.RecalculateTimetableConflictsAsync(id);
        


        TempData["Success"] = "Conflicts recalculated successfully.";
        return RedirectToAction(nameof(Details), new { id, tab = "conflicts" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveConflict(int id, int timetableId, string resolutionNote, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int userId) || !await permSvc.HasPermissionAsync(userId, "Timetables.ResolveConflicts")) return Forbid();
        
        await conflictService.MarkConflictResolvedAsync(id, resolutionNote, userId);
        TempData["Success"] = "Conflict marked as resolved.";
        return RedirectToAction(nameof(Details), new { id = timetableId, tab = "conflicts" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> IgnoreConflict(int id, int timetableId, string ignoreNote, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int userId) || !await permSvc.HasPermissionAsync(userId, "Timetables.IgnoreConflicts")) return Forbid();
        
        await conflictService.MarkConflictIgnoredAsync(id, ignoreNote, userId);
        TempData["Success"] = "Conflict ignored.";
        return RedirectToAction(nameof(Details), new { id = timetableId, tab = "conflicts" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReopenConflict(int id, int timetableId, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdStr, out int userId) || !await permSvc.HasPermissionAsync(userId, "Timetables.ResolveConflicts")) return Forbid();

        await conflictService.ReopenConflictAsync(id);
        TempData["Success"] = "Conflict reopened.";
        return RedirectToAction(nameof(Details), new { id = timetableId, tab = "conflicts" });
    }

    // -------------------- AJAX ENDPOINTS --------------------
    [HttpGet]
    public async Task<IActionResult> GetStudyYears(int programId)
    {
        var program = await _db.Programs.FindAsync(programId);
        if (program == null) return NotFound();
        
        var years = new List<object>();
        int maxYears = program.DurationYears > 0 ? program.DurationYears : 4; // default to 4 if not set
        for (int i = 1; i <= maxYears; i++)
        {
            years.Add(new { value = i, text = $"Year {i}" });
        }
        return Json(years);
    }

    [HttpGet]
    public async Task<IActionResult> GetGroups(int programId, int semesterId, int? studyYear)
    {
        var query = _db.Groups.AsNoTracking()
            .Where(g => g.IsActive && g.ProgramId == programId && g.SemesterId == semesterId);
            
        if (studyYear.HasValue && studyYear.Value > 0)
        {
            query = query.Where(g => g.Year == studyYear.Value);
        }

        var groups = await query.OrderBy(g => g.Year).ThenBy(g => g.Section)
            .Select(g => new { 
                id = g.Id, 
                code = g.Code, 
                name = g.Name, 
                year = g.Year, 
                section = g.Section, 
                studentsCount = g.StudentsCount 
            }).ToListAsync();

        return Json(groups);
    }

    [HttpGet]
    public async Task<IActionResult> GetAvailableLabSubgroups(int timetableId, int courseId, int groupId, int? currentSubgroupId = null)
    {
        var available = await _db.TimetableLabSubgroups.AsNoTracking()
            .Where(s => s.TimetableId == timetableId && s.CourseId == courseId && s.OriginalStudentGroupId == groupId)
            .Select(s => new UniversityTimetablingSystem.Web.ViewModels.AvailableLabSubgroup
            {
                Id = s.Id,
                Name = s.Name,
                StudentCount = s.StudentCount,
                RecommendedRoomName = s.RecommendedRoom != null ? s.RecommendedRoom.Name : null,
                IsCurrent = currentSubgroupId.HasValue && s.Id == currentSubgroupId.Value
            })
            .ToListAsync();

        return Json(available);
    }

    [HttpGet]
    public async Task<IActionResult> GetTimeSlots()
    {
        var slots = await _db.TimeSlots.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.StartTime)
            .Select(t => new { t.Id, t.Name, t.StartTime, t.EndTime })
            .ToListAsync();
            
        var formatted = slots.Select(t => new {
            id = t.Id,
            name = t.Name,
            time = $"{DateTime.Today.Add(t.StartTime):hh\\:mm tt} - {DateTime.Today.Add(t.EndTime):hh\\:mm tt}"
        });
            
        return Json(formatted);
    }

    // -------------------- PHASE 6: CONFLICT SUGGEST FIX --------------------
    [HttpGet]
    public async Task<IActionResult> SuggestRoomFix(int timetableId, int scheduleEntryId)
    {
        var entry = await _db.ScheduleEntries
            .Include(e => e.Course)
            .Include(e => e.Room)
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .FirstOrDefaultAsync(e => e.Id == scheduleEntryId && e.TimetableId == timetableId);

        if (entry == null || entry.Course == null)
            return Json(new { success = false, message = "Schedule entry not found." });

        var formVm = new UniversityTimetablingSystem.Web.ViewModels.SessionFormVm
        {
            Id = entry.Id,
            TimetableId = entry.TimetableId,
            CourseId = entry.CourseId,
            GroupId = entry.GroupId,
            InstructorId = entry.InstructorId,
            RoomId = entry.RoomId,
            TimeSlotId = entry.TimeSlotId,
            Day = entry.Day,
            SessionType = entry.IsPractical ? UniversityTimetablingSystem.Domain.Enums.CourseType.Practical : UniversityTimetablingSystem.Domain.Enums.CourseType.Theory,
            TimetableLabSubgroupId = entry.TimetableLabSubgroupId,
            DurationMinutes = (entry.DurationMinutes > 0 ? entry.DurationMinutes : 120).ToString(),
            Notes = entry.Notes
        };

        var validationResult = await _manualValidationService.ValidateSessionAsync(formVm);
        
        var candidates = new List<UniversityTimetablingSystem.Web.ViewModels.SuggestedRoomFixVm>();
        
        foreach (var r in validationResult.SuggestedRooms)
        {
            candidates.Add(new UniversityTimetablingSystem.Web.ViewModels.SuggestedRoomFixVm
            {
                ScheduleEntryId = entry.Id,
                CourseName = UniversityTimetablingSystem.Web.Helpers.L.Lang() == "ar" ? entry.Course.NameAr : entry.Course.NameEn,
                CourseCode = entry.Course.Code,
                CurrentRoomName = entry.Room?.Name ?? "-",
                SuggestedRoomId = r.RoomId,
                SuggestedRoomName = r.RoomName,
                SuggestedRoomType = r.Type,
                SuggestedRoomCapacity = r.Capacity,
                Reason = "No Conflicts",
                IsSafeCandidate = true
            });
        }

        return Json(new { success = true, data = candidates });
    }

    // -------------------- PHASE 7 & 8: APPLY ROOM FIX --------------------
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyRoomFix(int timetableId, int scheduleEntryId, int suggestedRoomId, [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permSvc, [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictSvc)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permSvc.HasPermissionAsync(uid, "Timetables.Edit"))
            return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("Permission denied") });

        var timetable = await _db.Timetables.FindAsync(timetableId);
        if (timetable == null)
            return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable not found") });
            
        if (!CanModifyTimetable(timetable)) return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("This timetable is locked and cannot be edited.") });

        var entry = await _db.ScheduleEntries
            .Include(e => e.Course)
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .FirstOrDefaultAsync(e => e.Id == scheduleEntryId && e.TimetableId == timetableId);

        if (entry == null || entry.Course == null)
            return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("Schedule entry does not belong to this timetable") });

        var room = await _db.Rooms.FindAsync(suggestedRoomId);
        if (room == null || !room.IsActive)
            return Json(new { success = false, message = UniversityTimetablingSystem.Web.Helpers.L.T("Room is no longer available") });

        var formVm = new UniversityTimetablingSystem.Web.ViewModels.SessionFormVm
        {
            Id = entry.Id,
            TimetableId = entry.TimetableId,
            CourseId = entry.CourseId,
            GroupId = entry.GroupId,
            InstructorId = entry.InstructorId,
            RoomId = suggestedRoomId,
            TimeSlotId = entry.TimeSlotId,
            Day = entry.Day,
            SessionType = entry.IsPractical ? UniversityTimetablingSystem.Domain.Enums.CourseType.Practical : UniversityTimetablingSystem.Domain.Enums.CourseType.Theory,
            TimetableLabSubgroupId = entry.TimetableLabSubgroupId,
            DurationMinutes = (entry.DurationMinutes > 0 ? entry.DurationMinutes : 120).ToString(),
            Notes = entry.Notes
        };

        var validationResult = await _manualValidationService.ValidateSessionAsync(formVm);
        if (validationResult.HasCriticalConflicts)
        {
            return Json(new { success = false, blocked = true, hasCritical = true, issues = validationResult.Issues, suggestedRooms = validationResult.SuggestedRooms, message = UniversityTimetablingSystem.Web.Helpers.L.T("Global conflict detected or room is busy. Please choose another room.") });
        }

        // Apply fix safely
        string oldRoomName = "-";
        if (entry.RoomId > 0)
        {
            var oldRoom = await _db.Rooms.FindAsync(entry.RoomId);
            if (oldRoom != null) oldRoomName = oldRoom.Name;
        }

        entry.RoomId = suggestedRoomId;
        entry.HasConflict = !validationResult.IsValid; 
        entry.ConflictNotes = validationResult.IsValid ? null : string.Join("; ", validationResult.Issues.Select(x => x.Message));

        await _db.SaveChangesAsync();

        // Log only on success
        try 
        {
            string logMsgAr = $"تم تغيير القاعة للحصة من {oldRoomName} إلى {room.Name} لمعالجة تعارض في القاعة.";
            string logMsgEn = $"Changed room for schedule entry from {oldRoomName} to {room.Name} to resolve a room conflict.";
            await _audit.LogAsync("Timetables.ApplyRoomFix", "Timetables", "Timetable", timetableId, timetable.Name, UniversityTimetablingSystem.Web.Helpers.L.Lang() == "ar" ? logMsgAr : logMsgEn);
        } catch { /* Ignore audit failures so it doesn't break the fix */ }

        // Recheck conflicts
        await conflictSvc.RecalculateTimetableConflictsAsync(timetableId);

        return Json(new { success = true, message = UniversityTimetablingSystem.Web.Helpers.L.T("Room fix applied successfully. The timetable conflicts have been rechecked.") });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckReadiness([FromBody] CheckReadinessRequest model, [FromServices] UniversityTimetablingSystem.Web.Services.ISchedulingReadinessService readinessService)
    {
        var result = await readinessService.CheckReadinessForCreateAsync(model);
        return Json(result);
    }

    [HttpGet]
    public async Task<IActionResult> GetCourseLoadPreview(
        int programId, int semesterId, int studyYear, string selectedGroupIds, 
        [FromServices] UniversityTimetablingSystem.Web.Services.ITimetableCoursePreviewService previewService)
    {
        var groupIds = ParseIntCsv(selectedGroupIds);
        var result = await previewService.GetCourseLoadPreviewAsync(programId, studyYear, semesterId, groupIds);
        return Json(result);
    }

    // -------------------- PHASE 2: SUBMIT FOR APPROVAL --------------------
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitForApproval(int id, 
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService,
        [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permissionService.HasPermissionAsync(uid, "Timetables.SubmitForApproval"))
        {
            return Forbid();
        }

        var summary = await conflictService.RecalculateTimetableConflictsAsync(id);
        if (summary.PendingCriticalCount > 0 || summary.CriticalCount > 0)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T("Cannot submit for approval because this timetable contains critical conflicts (e.g. Room, Instructor, or Group overlaps). Please resolve them first.");
            return RedirectToAction(nameof(Details), new { id, tab = "conflicts" });
        }

        if (summary.PendingWarningCount > 0 || summary.WarningCount > 0)
        {
            TempData["Warning"] = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable submitted, but it has unresolved warnings.");
        }

        try
        {
            await approvalService.SubmitForApprovalAsync(id, uid);
            TempData["Success"] = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable submitted for approval successfully.");
        }
        catch (Exception ex)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T(ex.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }
        [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResubmitForApproval(int id, 
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService,
        [FromServices] UniversityTimetablingSystem.Web.Services.IScheduleConflictService conflictService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (!int.TryParse(uidStr, out int uid) || !await permissionService.HasPermissionAsync(uid, "Timetables.SubmitForApproval") || !await permissionService.HasPermissionAsync(uid, "Timetables.ViewApprovalMatrix"))
        {
            return Forbid();
        }

        var summary = await conflictService.RecalculateTimetableConflictsAsync(id);
        if (summary.PendingCriticalCount > 0 || summary.CriticalCount > 0)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T("Cannot resubmit because this timetable contains critical conflicts. Please resolve them first.");
            return RedirectToAction(nameof(Details), new { id, tab = "conflicts" });
        }

        if (summary.PendingWarningCount > 0 || summary.WarningCount > 0)
        {
            TempData["Warning"] = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable resubmitted, but it has unresolved warnings.");
        }

        try
        {
            await approvalService.ResubmitForApprovalAsync(id, uid);
            TempData["Success"] = UniversityTimetablingSystem.Web.Helpers.L.T("New approval cycle started successfully.");
        }
        catch (Exception ex)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T(ex.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }


    // -------------------- PHASE 3: MY APPROVAL QUEUE --------------------
    [HttpGet]
    public async Task<IActionResult> MyApprovalQueue(
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        int uid = int.TryParse(uidStr, out var parsedUid) ? parsedUid : 0;
        
        // Either they have the explicit 'ViewMyQueue' or they are 'Approve' capable.
        if (!await permissionService.HasPermissionAsync(uid, "Timetables.Approve") &&
            !await permissionService.HasPermissionAsync(uid, "Approvals.ViewMyQueue"))
        {
            return Forbid();
        }

        var queue = await approvalService.GetReviewerQueueAsync(uid);
        
        // Pass to View
        return View(queue);
    }

    // -------------------- PHASE 3: APPROVE/REJECT --------------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveApproval(int id, 
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        int uid = int.TryParse(uidStr, out var parsedUid) ? parsedUid : 0;
        if (!await permissionService.HasPermissionAsync(uid, "Timetables.Approve"))
        {
            return Forbid();
        }

        try
        {
            await approvalService.ApproveAsync(id, uid);
            TempData["Success"] = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable approved successfully.");
        }
        catch (Exception ex)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T(ex.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectApproval(int id, string comment,
        [FromServices] UniversityTimetablingSystem.Application.Interfaces.ITimetableApprovalService approvalService,
        [FromServices] UniversityTimetablingSystem.Infrastructure.Services.IPermissionService permissionService)
    {
        var uidStr = User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier);
        int uid = int.TryParse(uidStr, out var parsedUid) ? parsedUid : 0;
        if (!await permissionService.HasPermissionAsync(uid, "Timetables.Reject"))
        {
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(comment))
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T("Rejection reason is required.");
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            await approvalService.RejectAsync(id, uid, comment);
            TempData["Success"] = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable rejected successfully.");
        }
        catch (Exception ex)
        {
            TempData["Error"] = UniversityTimetablingSystem.Web.Helpers.L.T(ex.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    // -------------------- LAB SPLIT PREVIEW --------------------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewLabSplits([FromForm] UniversityTimetablingSystem.Web.ViewModels.LabSplitPreviewRequestVm m, [FromServices] UniversityTimetablingSystem.Web.Services.ILabSplitPreviewService previewService)
    {
        var result = await previewService.GeneratePreviewAsync(m);
        return PartialView("_LabSplitPreviewResult", result);
    }

    private static List<int> ParseIntCsv(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) return new List<int>();
        var list = new List<int>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part.Trim(), out var id))
                list.Add(id);
        }
        return list;
    }

    private bool CanModifyTimetable(UniversityTimetablingSystem.Domain.Entities.Timetable t)
    {
        var isAuth = User.IsInRole(nameof(UniversityTimetablingSystem.Domain.Enums.UserRole.SystemAdministrator)) ||
                     User.IsInRole(nameof(UniversityTimetablingSystem.Domain.Enums.UserRole.AcademicCoordinator));
        if (!isAuth) return false;
        return t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Draft ||
               t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Generated ||
               t.Status == UniversityTimetablingSystem.Domain.Enums.TimetableStatus.NeedsRevision;
    }

    [HttpPost]
    [Authorize(Roles = "SystemAdministrator,AcademicCoordinator")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnToGenerated(int id)
    {
        var timetable = await _db.Timetables.FirstOrDefaultAsync(t => t.Id == id);
        if (timetable == null) return NotFound();
        if (timetable.Status != UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Approved && timetable.Status != UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Published)
        {
            return BadRequest(new { message = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable must be Approved or Published to be returned for editing.") });
        }
        timetable.Status = UniversityTimetablingSystem.Domain.Enums.TimetableStatus.Generated;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Timetables.ReturnToGenerated", "Timetables", "Timetable", timetable.Id, timetable.Name, "Timetable returned to Generated for editing.");
        return Json(new { success = true, message = UniversityTimetablingSystem.Web.Helpers.L.T("Timetable has been returned to Generated status and is now unlocked for editing. Note: You will need to submit it for approval again after you finish editing.") });
    }

}

