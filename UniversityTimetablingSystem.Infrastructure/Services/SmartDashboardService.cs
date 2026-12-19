using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.DTOs.Dashboard;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class SmartDashboardService : ISmartDashboardService
{
    private readonly AppDbContext _db;

    public SmartDashboardService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<SmartDashboardVm> GetDashboardAsync(
        int userId, 
        IEnumerable<string> roles, 
        string userName,
        SmartDashboardFilterVm filter)
    {
        bool isAr = System.Threading.Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "ar";
        var vm = new SmartDashboardVm();
        vm.Filters = filter ?? new SmartDashboardFilterVm();

        // 1. Populate Dropdowns
        var allSemesters = await _db.Semesters.AsNoTracking().OrderByDescending(s => s.Id).ToListAsync();
        vm.Semesters = allSemesters.Select(s => new DashboardDropdownItemVm { Value = s.Id.ToString(), Text = isAr ? s.NameAr : s.NameEn }).ToList();
        
        var allColleges = await _db.Colleges.AsNoTracking().OrderBy(c => c.NameEn).ToListAsync();
        vm.Colleges = allColleges.Select(c => new DashboardDropdownItemVm { Value = c.Id.ToString(), Text = isAr ? c.NameAr : c.NameEn }).ToList();

        if (vm.Filters.CollegeId.HasValue)
        {
            var depts = await _db.Departments.AsNoTracking().Where(d => d.CollegeId == vm.Filters.CollegeId.Value).OrderBy(d => d.NameEn).ToListAsync();
            vm.Departments = depts.Select(d => new DashboardDropdownItemVm { Value = d.Id.ToString(), Text = isAr ? d.NameAr : d.NameEn }).ToList();
        }
        else
        {
            var allDepts = await _db.Departments.AsNoTracking().OrderBy(d => d.NameEn).ToListAsync();
            vm.Departments = allDepts.Select(d => new DashboardDropdownItemVm { Value = d.Id.ToString(), Text = isAr ? d.NameAr : d.NameEn }).ToList();
        }

        var programsQuery = _db.Programs.AsNoTracking().AsQueryable();
        if (vm.Filters.DepartmentId.HasValue)
            programsQuery = programsQuery.Where(p => p.DepartmentId == vm.Filters.DepartmentId.Value);
        else if (vm.Filters.CollegeId.HasValue)
            programsQuery = programsQuery.Where(p => p.Department.CollegeId == vm.Filters.CollegeId.Value);
            
        vm.Programs = await programsQuery.OrderBy(p => p.NameEn)
            .Select(p => new DashboardDropdownItemVm { Value = p.Id.ToString(), Text = isAr ? p.NameAr : p.NameEn }).ToListAsync();
            
        vm.Statuses = Enum.GetValues<TimetableStatus>()
            .Select(s => new DashboardDropdownItemVm { Value = s.ToString(), Text = s.ToString() }).ToList();
            
        vm.StudyYears = new List<DashboardDropdownItemVm>
        {
            new DashboardDropdownItemVm { Value = "1", Text = "Year 1" },
            new DashboardDropdownItemVm { Value = "2", Text = "Year 2" },
            new DashboardDropdownItemVm { Value = "3", Text = "Year 3" },
            new DashboardDropdownItemVm { Value = "4", Text = "Year 4" },
            new DashboardDropdownItemVm { Value = "5", Text = "Year 5" }
        };

        // 2. Default Semester Logic
        if (!vm.Filters.SemesterId.HasValue && allSemesters.Any())
        {
            var semWithPublished = await _db.Timetables.AsNoTracking()
                .Where(t => t.Status == TimetableStatus.Published)
                .Select(t => t.SemesterId)
                .FirstOrDefaultAsync();
                
            if (semWithPublished != 0)
                vm.Filters.SemesterId = semWithPublished;
            else
            {
                var activeStatuses = new[] { 
                    TimetableStatus.Generated, TimetableStatus.SubmittedForApproval, 
                    TimetableStatus.UnderReview, TimetableStatus.NeedsRevision, 
                    TimetableStatus.Approved 
                };
                var semWithActive = await _db.Timetables.AsNoTracking()
                    .Where(t => activeStatuses.Contains(t.Status))
                    .Select(t => t.SemesterId)
                    .FirstOrDefaultAsync();
                    
                if (semWithActive != 0)
                    vm.Filters.SemesterId = semWithActive;
                else
                    vm.Filters.SemesterId = allSemesters.First().Id;
            }
        }

        // 3. Base Timetables Query
        var query = _db.Timetables.AsNoTracking()
            .Include(t => t.Program)
            .Include(t => t.Semester)
            .AsQueryable();

        if (vm.Filters.SemesterId.HasValue)
            query = query.Where(t => t.SemesterId == vm.Filters.SemesterId.Value);

        if (vm.Filters.ProgramId.HasValue)
            query = query.Where(t => t.ProgramId == vm.Filters.ProgramId.Value);
        else if (vm.Filters.DepartmentId.HasValue)
            query = query.Where(t => t.Program.DepartmentId == vm.Filters.DepartmentId.Value);
        else if (vm.Filters.CollegeId.HasValue)
            query = query.Where(t => t.Program.Department.CollegeId == vm.Filters.CollegeId.Value);
            
        if (vm.Filters.StudyYear.HasValue)
            query = query.Where(t => t.StudyYear == vm.Filters.StudyYear.Value);
            
        if (!string.IsNullOrEmpty(vm.Filters.Status))
        {
            if (Enum.TryParse<TimetableStatus>(vm.Filters.Status, out var st))
                query = query.Where(t => t.Status == st);
        }

        // Apply Scope Filter
        if (!string.IsNullOrEmpty(vm.Filters.Scope) && vm.Filters.Scope != "All")
        {
            if (vm.Filters.Scope == "Published")
                query = query.Where(t => t.Status == TimetableStatus.Published);
            else if (vm.Filters.Scope == "ActiveResourceHolding")
            {
                var activeStatuses = new[] { 
                    TimetableStatus.Generated, TimetableStatus.SubmittedForApproval, 
                    TimetableStatus.UnderReview, TimetableStatus.NeedsRevision, 
                    TimetableStatus.Approved, TimetableStatus.Published 
                };
                query = query.Where(t => activeStatuses.Contains(t.Status));
            }
            else if (vm.Filters.Scope == "UnderReview")
                query = query.Where(t => t.Status == TimetableStatus.UnderReview);
            else if (vm.Filters.Scope == "NeedsAction")
                query = query.Where(t => t.Status == TimetableStatus.NeedsRevision || t.Status == TimetableStatus.SubmittedForApproval);
        }

        var timetables = await query.ToListAsync();
        var timetableIds = timetables.Select(t => t.Id).ToList();

        if (!timetableIds.Any())
            return vm;

        // 4. Phase 1 Metrics: Timetable Pipeline
        var statuses = Enum.GetValues<TimetableStatus>();
        foreach (var status in statuses)
        {
            int count = timetables.Count(t => t.Status == status);
            string css = status switch {
                TimetableStatus.Draft => "secondary",
                TimetableStatus.Generated => "info",
                TimetableStatus.SubmittedForApproval => "warning",
                TimetableStatus.UnderReview => "primary",
                TimetableStatus.NeedsRevision => "danger",
                TimetableStatus.Approved => "success",
                TimetableStatus.Published => "success",
                TimetableStatus.Archived => "dark",
                _ => "secondary"
            };
            
            vm.TimetablePipeline.Add(new TimetablePipelineItemVm {
                Status = status.ToString(),
                Count = count,
                CssClass = css,
                ActionUrl = $"/Timetables?status={status}"
            });
        }

        // 5. Aggregate Schedule Entries for KPIs
        var entriesStats = await _db.ScheduleEntries.AsNoTracking()
            .Where(e => timetableIds.Contains(e.TimetableId))
            .GroupBy(e => 1)
            .Select(g => new {
                TotalSessions = g.Count(),
                RoomsUsed = g.Select(x => x.RoomId).Distinct().Count(),
                InstructorsUsed = g.Select(x => x.InstructorId).Distinct().Count()
            })
            .FirstOrDefaultAsync();

        var unscheduledCount = await _db.UnscheduledSessions.AsNoTracking()
            .Where(u => timetableIds.Contains(u.TimetableId))
            .CountAsync();

        var conflictsCount = await _db.ScheduleConflicts.AsNoTracking()
            .Where(c => timetableIds.Contains(c.TimetableId) && c.Status == "Pending")
            .CountAsync();

        // --- PHASE 2: Scheduling Readiness & Data Health ---
        int readinessIssuesCount = 0;
        
        var allCourses = await _db.Courses.AsNoTracking().Include(c => c.CoursePrograms).Include(c => c.ProgramCoursePlanItems).Include(c => c.CourseInstructors).ToListAsync();
        var coursesInPlan = allCourses.Where(c => c.ProgramCoursePlanItems.Any()).ToList();

        int unassignedCourses = allCourses.Count(c => !c.CoursePrograms.Any() && !c.ProgramCoursePlanItems.Any());
        if (unassignedCourses > 0)
        {
            readinessIssuesCount++;
            vm.DataQuality.Add(new DataQualityIssueVm {
                Title = "Unassigned Catalog Courses",
                Count = unassignedCourses,
                Severity = "info",
                Recommendation = "Courses without Program assignments are inactive.",
                ActionUrl = "javascript:openDataHealthModal('Unassigned')",
                ActionText = "View Catalog"
            });
        }

        int missingTheoryInst = coursesInPlan.Count(c => c.LectureHours > 0 && !c.CourseInstructors.Any(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Theory));
        if (missingTheoryInst > 0)
        {
            readinessIssuesCount++;
            vm.DataQuality.Add(new DataQualityIssueVm {
                Title = "Missing Theory Instructors",
                Count = missingTheoryInst,
                Severity = "critical",
                Recommendation = "Assign theory instructors to active plan courses.",
                ActionUrl = "javascript:openDataHealthModal('MissingTheory')",
                ActionText = "View Affected Items"
            });
        }

        int missingPracticalInst = coursesInPlan.Count(c => c.LabHours > 0 && !c.CourseInstructors.Any(ci => ci.SessionType == UniversityTimetablingSystem.Domain.Enums.InstructorSessionType.Practical));
        if (missingPracticalInst > 0)
        {
            readinessIssuesCount++;
            vm.DataQuality.Add(new DataQualityIssueVm {
                Title = "Missing Practical Instructors",
                Count = missingPracticalInst,
                Severity = "critical",
                Recommendation = "Assign practical instructors to active plan lab courses.",
                ActionUrl = "javascript:openDataHealthModal('MissingPractical')",
                ActionText = "View Affected Items"
            });
        }
        
        var allRooms = await _db.Rooms.AsNoTracking().Where(r => r.IsActive).ToListAsync();
        int missingCapacity = allRooms.Count(r => r.Capacity <= 0);
        if (missingCapacity > 0)
        {
            readinessIssuesCount++;
            vm.DataQuality.Add(new DataQualityIssueVm {
                Title = "Rooms Missing Capacity",
                Count = missingCapacity,
                Severity = "critical",
                Recommendation = "Update room capacities to prevent overload issues.",
                ActionUrl = "javascript:openDataHealthModal('MissingCapacity')",
                ActionText = "View Affected Items"
            });
        }

        int approvedNotPublished = timetables.Count(t => t.Status == TimetableStatus.Approved);
        if (approvedNotPublished > 0)
        {
            readinessIssuesCount++;
            vm.DataQuality.Add(new DataQualityIssueVm {
                Title = "Approved but Not Published",
                Count = approvedNotPublished,
                Severity = "info",
                Recommendation = "Publish these timetables to make them visible to students.",
                ActionUrl = "/Timetables?status=Approved",
                ActionText = "Review Timetables"
            });
        }

        // 6. Populate KPIs (8 Compact Cards)
        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Total Timetables",
            Count = timetables.Count,
            Icon = "bi-calendar",
            Severity = "primary",
            ActionText = "View All",
            ActionUrl = "/Timetables"
        });
        
        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Generated",
            Count = timetables.Count(t => t.Status == TimetableStatus.Generated),
            Icon = "bi-magic",
            Severity = "info",
            ActionText = "View Details",
            ActionUrl = "javascript:openKpiModal('Generated')"
        });
        
        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Under Review",
            Count = timetables.Count(t => t.Status == TimetableStatus.UnderReview || t.Status == TimetableStatus.SubmittedForApproval),
            Icon = "bi-search",
            Severity = "warning",
            ActionText = "Review",
            ActionUrl = "/Timetables?status=UnderReview"
        });

        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Published",
            Count = timetables.Count(t => t.Status == TimetableStatus.Published),
            Icon = "bi-check-circle",
            Severity = "success",
            ActionText = "View All",
            ActionUrl = "/Timetables?status=Published"
        });

        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Scheduled Sessions",
            Count = entriesStats?.TotalSessions ?? 0,
            Icon = "bi-grid",
            Severity = "primary",
            ActionText = "View Schedules",
            ActionUrl = "/Timetables"
        });

        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Unscheduled Sessions",
            Count = unscheduledCount,
            Icon = "bi-exclamation-triangle",
            Severity = unscheduledCount > 0 ? "danger" : "success",
            ActionText = "Resolve",
            ActionUrl = "javascript:openKpiModal('Unscheduled')"
        });

        vm.Kpis.Add(new DashboardKpiVm {
            Title = "Active Conflicts",
            Count = conflictsCount,
            Icon = "bi-shield-exclamation",
            Severity = conflictsCount > 0 ? "danger" : "success",
            ActionText = "Resolve",
            ActionUrl = "/GlobalConflicts"
        });

        var readinessKpi = new DashboardKpiVm {
            Title = "Readiness Issues",
            Count = readinessIssuesCount,
            Icon = "bi-database-exclamation",
            Severity = readinessIssuesCount > 0 ? "warning" : "success",
            ActionText = "Review",
            ActionUrl = "#data-health"
        };
        vm.Kpis.Add(readinessKpi);


        // 7. Recent Timetables
        var recentTimetables = timetables.OrderByDescending(t => t.CreatedAt).Take(10).ToList();
        foreach (var t in recentTimetables)
        {
            var tEntriesCount = await _db.ScheduleEntries.AsNoTracking().CountAsync(e => e.TimetableId == t.Id);
            var tUnscheduledCount = await _db.UnscheduledSessions.AsNoTracking().CountAsync(e => e.TimetableId == t.Id);
            var tConflictsCount = await _db.ScheduleConflicts.AsNoTracking().CountAsync(e => e.TimetableId == t.Id && e.Status == "Pending");
            
            var totalRequired = tEntriesCount + tUnscheduledCount;
            int completion = totalRequired > 0 ? (int)Math.Round((double)tEntriesCount / totalRequired * 100) : 0;

            string statusCss = t.Status switch {
                TimetableStatus.Draft => "bg-secondary",
                TimetableStatus.Published => "bg-success",
                TimetableStatus.Approved => "bg-success",
                TimetableStatus.NeedsRevision => "bg-danger",
                _ => "bg-primary"
            };

            vm.RecentTimetables.Add(new RecentTimetableVm {
                TimetableId = t.Id,
                Name = t.Name ?? $"Timetable #{t.Id}",
                Program = t.Program?.NameEn ?? "-",
                Semester = t.Semester?.NameEn ?? "-",
                StudyYear = $"Year {t.StudyYear}",
                Status = t.Status.ToString(),
                StatusCssClass = statusCss,
                ScheduledSessions = tEntriesCount,
                UnscheduledSessions = tUnscheduledCount,
                Conflicts = tConflictsCount,
                CompletionPercentage = completion,
                DetailsUrl = $"/Timetables/Details/{t.Id}"
            });
        }
        
        // --- PHASE 2: Room Analytics ---
        var allEntries = await _db.ScheduleEntries.AsNoTracking().Where(e => timetableIds.Contains(e.TimetableId)).ToListAsync();
        var validRoomEntries = allEntries.Where(e => e.RoomId > 0).ToList();
        var roomIdsUsed = validRoomEntries.Select(e => e.RoomId).Distinct().ToList();
        
        var activeRoomIdSet = allRooms.Select(r => r.Id).ToHashSet();
        var usedActiveRoomCount = roomIdsUsed.Count(id => activeRoomIdSet.Contains(id));
        vm.Rooms.TotalRooms = allRooms.Count;
        vm.Rooms.ActiveRooms = allRooms.Count;
        vm.Rooms.UsedRooms = usedActiveRoomCount;
        vm.Rooms.UnusedRooms = Math.Max(0, allRooms.Count - usedActiveRoomCount);
        
        var roomUsageCounts = validRoomEntries
            .GroupBy(e => e.RoomId)
            .Select(g => new { RoomId = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .ToList();
            
        int totalSlotsAcrossAllRooms = allRooms.Count * 40; 
        if (totalSlotsAcrossAllRooms > 0)
        {
            vm.Rooms.AverageUtilization = Math.Round((decimal)allEntries.Count / totalSlotsAcrossAllRooms * 100, 1);
        }

        foreach (var rUsage in roomUsageCounts.Take(5))
        {
            var r = allRooms.FirstOrDefault(x => x.Id == rUsage.RoomId);
            if (r != null)
            {
                vm.Rooms.TopRooms.Add(new RoomUsageVm {
                    RoomName = r.Name ?? $"Room {r.Id}",
                    SessionsCount = rUsage.Count,
                    UtilizationPercentage = Math.Round((decimal)rUsage.Count / 40 * 100, 1),
                    ActionUrl = $"/Rooms/Details/{r.Id}"
                });
            }
        }

        // --- PHASE 2: Instructor Analytics ---
        var allInstructors = await _db.Instructors.AsNoTracking().Where(i => i.IsActive).ToListAsync();
        var validInstEntries = allEntries.Where(e => e.InstructorId != null).ToList();
        var instUsageCounts = validInstEntries
            .GroupBy(e => e.InstructorId ?? 0)
            .Select(g => new { InstId = g.Key, Count = g.Count() })
            .OrderByDescending(g => g.Count)
            .ToList();

        vm.Instructors.TotalInstructors = allInstructors.Count;
        vm.Instructors.ActiveInstructors = allInstructors.Count;
        
        foreach (var usage in instUsageCounts)
        {
            if (usage.Count >= 12) vm.Instructors.HighLoad++;
            else if (usage.Count >= 6) vm.Instructors.ModerateLoad++;
            else vm.Instructors.LowLoad++;
        }
        var activeInstIdSet = allInstructors.Select(i => i.Id).ToHashSet();
        var usedActiveInstCount = instUsageCounts.Count(u => activeInstIdSet.Contains(u.InstId));
        vm.Instructors.NoLoad = Math.Max(0, allInstructors.Count - usedActiveInstCount);

        foreach (var iUsage in instUsageCounts.Take(5))
        {
            var inst = allInstructors.FirstOrDefault(x => x.Id == iUsage.InstId);
            if (inst != null)
            {
                vm.Instructors.TopInstructors.Add(new InstructorLoadVm {
                    InstructorName = inst.NameEn ?? $"Inst {inst.Id}",
                    SessionsCount = iUsage.Count,
                    LoadLevel = iUsage.Count >= 12 ? "High" : iUsage.Count >= 6 ? "Moderate" : "Low",
                    ActionUrl = $"/Instructors/Details/{inst.Id}"
                });
            }
        }

        var availIds = await _db.InstructorAvailability.AsNoTracking().Select(a => a.InstructorId).Distinct().ToListAsync();
        vm.Instructors.WithoutAvailability = allInstructors.Count(i => !availIds.Contains(i.Id));

        if (vm.Instructors.WithoutAvailability > 0)
        {
            readinessIssuesCount++; // Add to overall readiness count
            readinessKpi.Count = readinessIssuesCount;
            readinessKpi.Severity = "warning";
            vm.DataQuality.Add(new DataQualityIssueVm {
                Title = "Instructors Without Availability",
                Count = vm.Instructors.WithoutAvailability,
                Severity = "warning",
                Recommendation = "Instructors must have availability set for optimal scheduling.",
                ActionUrl = "javascript:openDataHealthModal('MissingAvailability')",
                ActionText = "View Affected Items"
            });
        }

        // --- PHASE 3: Visualizations & Approvals ---
        
        // 1. Weekly Heatmap
        var dayGroups = allEntries.GroupBy(e => e.Day).ToList();
        vm.WeeklyHeatmap.Days = Enum.GetNames<DayOfWeekEnum>().ToList();
        var rawTimeSlots = await _db.TimeSlots.AsNoTracking()
            .OrderBy(t => t.OrderIndex)
            .Select(t => new { t.StartTime, t.EndTime })
            .ToListAsync();
        vm.WeeklyHeatmap.TimeSlots = rawTimeSlots
            .Select(t => t.StartTime.ToString(@"hh\:mm") + " - " + t.EndTime.ToString(@"hh\:mm"))
            .ToList();
        
        int maxCount = 0;
        foreach (var dayGrp in dayGroups)
        {
            var slotGroups = dayGrp.GroupBy(e => e.TimeSlotId).ToList();
            foreach (var sg in slotGroups)
            {
                int cnt = sg.Count();
                if (cnt > maxCount) maxCount = cnt;
                
                vm.WeeklyHeatmap.Cells.Add(new WeeklyHeatmapCellVm {
                    Day = dayGrp.Key.ToString(),
                    TimeSlotId = sg.Key,
                    Count = cnt,
                    IntensityClass = cnt > 10 ? "heatmap-cell--max" : cnt > 5 ? "heatmap-cell--medium" : "heatmap-cell--low"
                });
            }
        }
        vm.WeeklyHeatmap.MaxValue = maxCount;

        // 2. Unscheduled Center
        var allUnscheduled = await _db.UnscheduledSessions.AsNoTracking()
            .Where(u => timetableIds.Contains(u.TimetableId))
            .Include(u => u.Timetable)
            .ToListAsync();
            
        vm.Unscheduled.TotalUnscheduled = allUnscheduled.Count;
        vm.Unscheduled.AffectedTimetables = allUnscheduled.Select(u => u.TimetableId).Distinct().Count();
        vm.Unscheduled.AffectedCourses = allUnscheduled.Select(u => u.CourseId).Distinct().Count();
        
        vm.Unscheduled.Reasons = allUnscheduled.GroupBy(u => u.FailureReasonTitle ?? "Unknown")
            .Select(g => new UnscheduledReasonVm { Reason = g.Key, Count = g.Count() })
            .ToList();
        
        vm.Unscheduled.TopCourses = allUnscheduled.GroupBy(u => u.CourseId)
            .Select(g => new CourseProblemVm { CourseId = g.Key ?? 0, CourseName = allCourses.FirstOrDefault(c => c.Id == g.Key)?.NameEn ?? "Unknown", IssueCount = g.Count() })
            .OrderByDescending(g => g.IssueCount).Take(5).ToList();
            
        vm.Unscheduled.TopTimetables = allUnscheduled.GroupBy(u => new { u.TimetableId, u.Timetable?.Name })
            .Select(g => new TimetableProblemVm { TimetableId = g.Key.TimetableId, TimetableName = g.Key.Name ?? "Timetable", IssueCount = g.Count(), ActionUrl = $"/Timetables/Details/{g.Key.TimetableId}" })
            .OrderByDescending(g => g.IssueCount).Take(5).ToList();

        // 3. Conflict Overview
        var allConflicts = await _db.ScheduleConflicts.AsNoTracking()
            .Where(c => timetableIds.Contains(c.TimetableId) && c.Status == "Pending")
            .ToListAsync();
            
        vm.Conflicts.TotalConflicts = allConflicts.Count;
        vm.Conflicts.TimetablesWithConflicts = allConflicts.Select(c => c.TimetableId).Distinct().Count();
        vm.Conflicts.RoomConflicts = allConflicts.Count(c => c.ConflictType == "Room");
        vm.Conflicts.InstructorConflicts = allConflicts.Count(c => c.ConflictType == "Instructor");
        vm.Conflicts.GroupConflicts = allConflicts.Count(c => c.ConflictType == "Group");
        vm.Conflicts.LabSubgroupConflicts = allConflicts.Count(c => c.ConflictType == "LabSubgroup");
        vm.Conflicts.GlobalConflicts = 0;
        
        foreach (var c in allConflicts.Take(5))
        {
            vm.Conflicts.TopConflicts.Add(new ConflictMiniVm {
                Description = c.Description,
                Type = c.ConflictType,
                Severity = c.Severity.ToString(),
                ActionUrl = $"/Timetables/Details/{c.TimetableId}"
            });
        }

        // 4. Approval Overview
        vm.Approvals.UnderReviewTotal = timetables.Count(t => t.Status == TimetableStatus.UnderReview || t.Status == TimetableStatus.SubmittedForApproval);
        vm.Approvals.NeedsRevision = timetables.Count(t => t.Status == TimetableStatus.NeedsRevision);
        vm.Approvals.ApprovedNotPublished = timetables.Count(t => t.Status == TimetableStatus.Approved);
        
        var pendingDecisions = await _db.TimetableApprovalDecisions.AsNoTracking()
            .Where(d => timetableIds.Contains(d.TimetableId) && d.ApprovalRequest != null && d.ApprovalRequest.IsActive && d.Decision == UniversityTimetablingSystem.Domain.Enums.ApprovalDecisionStatus.Pending)
            .ToListAsync();
            
        vm.Approvals.PendingAtHead = pendingDecisions.Count(d => d.RequiredRoleKey == UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey.HeadOfDepartment);
        vm.Approvals.PendingAtQuality = pendingDecisions.Count(d => d.RequiredRoleKey == UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey.QualityOfficer);
        vm.Approvals.PendingAtDean = pendingDecisions.Count(d => d.RequiredRoleKey == UniversityTimetablingSystem.Domain.Enums.ApprovalRoleKey.DeanOfFaculty);

        var pendingTimetables = timetables.Where(t => t.Status == TimetableStatus.SubmittedForApproval || t.Status == TimetableStatus.UnderReview).Take(5);
        foreach (var pt in pendingTimetables)
        {
            vm.Approvals.PendingItems.Add(new ApprovalQueueMiniVm {
                TimetableId = pt.Id,
                TimetableName = pt.Name ?? $"Timetable {pt.Id}",
                CurrentStage = pt.Status.ToString(),
                ActionUrl = $"/Timetables/Details/{pt.Id}"
            });
        }

        // 5. Smart Insights
        if (vm.Unscheduled.TotalUnscheduled > 0)
        {
            vm.SmartInsights.Add(new SmartInsightVm {
                Type = "Warning",
                Title = "Unscheduled Sessions Alert",
                Message = "UnscheduledSessionsAlertMessage",
                Severity = "danger",
                ActionText = "Resolve",
                ActionUrl = "#unscheduled"
            });
        }
        
        if (vm.Conflicts.TotalConflicts > 0)
        {
            vm.SmartInsights.Add(new SmartInsightVm {
                Type = "Warning",
                Title = "Active Conflicts Detected",
                Message = $"You have {vm.Conflicts.TotalConflicts} unresolved conflicts requiring immediate attention.",
                Severity = "warning",
                ActionText = "Resolve",
                ActionUrl = "/GlobalConflicts"
            });
        }
        
        if (vm.Rooms.AverageUtilization > 85)
        {
            vm.SmartInsights.Add(new SmartInsightVm {
                Type = "Info",
                Title = "High Room Utilization",
                Message = $"Average room utilization is high ({vm.Rooms.AverageUtilization}%). Consider adding more rooms or expanding operational hours.",
                Severity = "info",
                ActionText = "View Analytics",
                ActionUrl = "#rooms"
            });
        }
        
        if (vm.Rooms.AverageUtilization < 40 && vm.Rooms.TotalRooms > 0)
        {
            vm.SmartInsights.Add(new SmartInsightVm {
                Type = "Recommendation",
                Title = "Room Optimization Opportunity",
                Message = $"Average room utilization is low ({vm.Rooms.AverageUtilization}%). You may be able to consolidate schedules to fewer rooms to save resources.",
                Severity = "info",
                ActionText = "View Analytics",
                ActionUrl = "#rooms"
            });
        }
        
        if (vm.Approvals.UnderReviewTotal > 0)
        {
            vm.SmartInsights.Add(new SmartInsightVm {
                Type = "Recommendation",
                Title = "Action Required: Approvals",
                Message = $"You have {vm.Approvals.UnderReviewTotal} timetables waiting for review.",
                Severity = "primary",
                ActionText = "Open Approvals",
                ActionUrl = "#approvals"
            });
        }
        
        if (!vm.SmartInsights.Any())
        {
            vm.SmartInsights.Add(new SmartInsightVm {
                Type = "Info",
                Title = "System Optimal",
                Message = "All metrics are within acceptable ranges. No immediate actions required.",
                Severity = "success"
            });
        }

        return vm;
    }

    // --- PHASE 2: New Drill-down and Filter Methods ---
    
    public async Task<List<DashboardDropdownItemVm>> GetDepartmentsByCollegeAsync(int collegeId)
    {
        bool isAr = System.Threading.Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "ar";
        var depts = await _db.Departments.AsNoTracking().Where(d => d.CollegeId == collegeId).OrderBy(d => d.NameEn).ToListAsync();
        return depts.Select(d => new DashboardDropdownItemVm { Value = d.Id.ToString(), Text = isAr ? d.NameAr : d.NameEn }).ToList();
    }

    public async Task<List<DashboardDropdownItemVm>> GetProgramsByDepartmentAsync(int departmentId)
    {
        bool isAr = System.Threading.Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "ar";
        var progs = await _db.Programs.AsNoTracking().Where(p => p.DepartmentId == departmentId).OrderBy(p => p.NameEn).ToListAsync();
        return progs.Select(p => new DashboardDropdownItemVm { Value = p.Id.ToString(), Text = isAr ? p.NameAr : p.NameEn }).ToList();
    }

    public async Task<DashboardDataHealthDetailVm> GetDataHealthDetailsAsync(string issueType, SmartDashboardFilterVm filter)
    {
        var vm = new DashboardDataHealthDetailVm { IssueType = issueType, Title = "Affected Items" };
        var allCourses = await _db.Courses.AsNoTracking().Include(c => c.CoursePrograms).Include(c => c.ProgramCoursePlanItems).Include(c => c.CourseInstructors).ToListAsync();
        var coursesInPlan = allCourses.Where(c => c.ProgramCoursePlanItems.Any()).ToList();

        if (issueType == "MissingTheory")
        {
            vm.Title = "Missing Theory Instructors";
            var affected = coursesInPlan.Where(c => c.LectureHours > 0 && !c.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Theory)).Take(50);
            foreach (var c in affected)
            {
                vm.AffectedItems.Add(new DashboardDataHealthAffectedItemVm {
                    ItemName = $"{c.Code} - {c.NameEn}",
                    Subtext1 = $"Theory Hours: {c.LectureHours}",
                    ActionText = "Edit Course",
                    ActionUrl = $"/Courses/Edit/{c.Id}"
                });
            }
        }
        else if (issueType == "MissingPractical")
        {
            vm.Title = "Missing Practical Instructors";
            var affected = coursesInPlan.Where(c => c.LabHours > 0 && !c.CourseInstructors.Any(ci => ci.SessionType == InstructorSessionType.Practical)).Take(50);
            foreach (var c in affected)
            {
                vm.AffectedItems.Add(new DashboardDataHealthAffectedItemVm {
                    ItemName = $"{c.Code} - {c.NameEn}",
                    Subtext1 = $"Practical Hours: {c.LabHours}",
                    ActionText = "Edit Course",
                    ActionUrl = $"/Courses/Edit/{c.Id}"
                });
            }
        }
        else if (issueType == "MissingCapacity")
        {
            vm.Title = "Rooms Missing Capacity";
            var rooms = await _db.Rooms.AsNoTracking().Where(r => r.IsActive && r.Capacity <= 0).Take(50).ToListAsync();
            foreach (var r in rooms)
            {
                vm.AffectedItems.Add(new DashboardDataHealthAffectedItemVm {
                    ItemName = r.Name ?? "-",
                    Subtext1 = $"Type: {r.Type}",
                    ActionText = "Edit Room",
                    ActionUrl = $"/Rooms/Edit/{r.Id}"
                });
            }
        }
        else if (issueType == "MissingAvailability")
        {
            vm.Title = "Instructors Without Availability";
            var availIds = await _db.InstructorAvailability.AsNoTracking().Select(a => a.InstructorId).Distinct().ToListAsync();
            var insts = await _db.Instructors.AsNoTracking().Where(i => i.IsActive && !availIds.Contains(i.Id)).Take(50).ToListAsync();
            foreach (var i in insts)
            {
                vm.AffectedItems.Add(new DashboardDataHealthAffectedItemVm {
                    ItemName = i.NameEn ?? "-",
                    Subtext1 = "-",
                    ActionText = "Open Availability",
                    ActionUrl = $"/Instructors/Availability/{i.Id}"
                });
            }
        }
        else if (issueType == "Unassigned")
        {
            vm.Title = "Unassigned Catalog Courses";
            var affected = allCourses.Where(c => !c.CoursePrograms.Any() && !c.ProgramCoursePlanItems.Any()).Take(50);
            foreach (var c in affected)
            {
                vm.AffectedItems.Add(new DashboardDataHealthAffectedItemVm {
                    ItemName = $"{c.Code} - {c.NameEn}",
                    Subtext1 = "-",
                    ActionText = "Assign Course",
                    ActionUrl = $"/Courses/Edit/{c.Id}"
                });
            }
        }
        
        return vm;
    }

    public async Task<List<DashboardUnscheduledSessionDetailVm>> GetUnscheduledSessionsDetailsAsync(SmartDashboardFilterVm filter)
    {
        var list = new List<DashboardUnscheduledSessionDetailVm>();
        var query = _db.UnscheduledSessions.AsNoTracking()
            .Include(u => u.Timetable).ThenInclude(t => t.Program)
            .AsQueryable();
            
        if (filter.SemesterId.HasValue) query = query.Where(u => u.Timetable.SemesterId == filter.SemesterId.Value);
        if (filter.ProgramId.HasValue) query = query.Where(u => u.Timetable.ProgramId == filter.ProgramId.Value);
        
        var items = await query.Take(50).ToListAsync();
        foreach(var item in items)
        {
            list.Add(new DashboardUnscheduledSessionDetailVm {
                TimetableName = item.Timetable?.Name ?? "-",
                ProgramName = item.Timetable?.Program?.NameEn ?? "-",
                StudyYear = $"Year {item.Timetable?.StudyYear}",
                CourseName = item.CourseName ?? "-",
                Reason = item.FailureReasonTitle ?? "Unknown",
                ActionUrl = $"/Timetables/Details/{item.TimetableId}"
            });
        }
        return list;
    }

    public async Task<List<DashboardGeneratedTimetableVm>> GetGeneratedTimetablesDetailsAsync(SmartDashboardFilterVm filter)
    {
        var list = new List<DashboardGeneratedTimetableVm>();
        var query = _db.Timetables.AsNoTracking().Include(t => t.Program).Where(t => t.Status == TimetableStatus.Generated).AsQueryable();
        if (filter.SemesterId.HasValue) query = query.Where(t => t.SemesterId == filter.SemesterId.Value);
        if (filter.ProgramId.HasValue) query = query.Where(t => t.ProgramId == filter.ProgramId.Value);
        
        var items = await query.Take(50).ToListAsync();
        foreach(var t in items)
        {
            var tEntriesCount = await _db.ScheduleEntries.AsNoTracking().CountAsync(e => e.TimetableId == t.Id);
            var tUnscheduledCount = await _db.UnscheduledSessions.AsNoTracking().CountAsync(e => e.TimetableId == t.Id);
            var tConflictsCount = await _db.ScheduleConflicts.AsNoTracking().CountAsync(e => e.TimetableId == t.Id && e.Status == "Pending");
            
            list.Add(new DashboardGeneratedTimetableVm {
                TimetableName = t.Name ?? "-",
                ProgramName = t.Program?.NameEn ?? "-",
                StudyYear = $"Year {t.StudyYear}",
                ScheduledSessions = tEntriesCount,
                UnscheduledSessions = tUnscheduledCount,
                Conflicts = tConflictsCount,
                ActionUrl = $"/Timetables/Details/{t.Id}"
            });
        }
        return list;
    }
}
