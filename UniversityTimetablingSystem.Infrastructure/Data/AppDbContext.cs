using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;

namespace UniversityTimetablingSystem.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<College> Colleges => Set<College>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Domain.Entities.Program> Programs => Set<Domain.Entities.Program>();
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomReservation> RoomReservations => Set<RoomReservation>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Instructor> Instructors => Set<Instructor>();
    public DbSet<InstructorAvailability> InstructorAvailability => Set<InstructorAvailability>();
    public DbSet<InstructorProfileSubmission> InstructorProfileSubmissions => Set<InstructorProfileSubmission>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Timetable> Timetables => Set<Timetable>();
    public DbSet<ScheduleEntry> ScheduleEntries => Set<ScheduleEntry>();
    public DbSet<GenerationRun> GenerationRuns => Set<GenerationRun>();
    public DbSet<UnscheduledSession> UnscheduledSessions => Set<UnscheduledSession>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<CourseGroup> CourseGroups => Set<CourseGroup>();

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermissionOverride> UserPermissionOverrides => Set<UserPermissionOverride>();
    public DbSet<TimetableLabSubgroup> TimetableLabSubgroups => Set<TimetableLabSubgroup>();
    public DbSet<TimetableGroupSnapshot> TimetableGroupSnapshots => Set<TimetableGroupSnapshot>();

    public DbSet<ScheduleConflict> ScheduleConflicts => Set<ScheduleConflict>();

    public DbSet<CourseProgram> CoursePrograms => Set<CourseProgram>();
    public DbSet<CourseInstructor> CourseInstructors => Set<CourseInstructor>();
    public DbSet<CourseCollege> CourseColleges => Set<CourseCollege>();
    public DbSet<CourseDepartment> CourseDepartments => Set<CourseDepartment>();
    public DbSet<CourseSemester> CourseSemesters => Set<CourseSemester>();
    public DbSet<ProgramCoursePlanItem> ProgramCoursePlanItems => Set<ProgramCoursePlanItem>();
    public DbSet<TimetableApprovalRequest> TimetableApprovalRequests => Set<TimetableApprovalRequest>();
    public DbSet<TimetableApprovalDecision> TimetableApprovalDecisions => Set<TimetableApprovalDecision>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<SystemSetting>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(150);
            e.Property(x => x.DataType).HasMaxLength(50);
            e.Property(x => x.SettingGroup).HasMaxLength(80);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.IsSensitive).HasDefaultValue(false);
        });

        b.Entity<User>().HasIndex(x => x.Username).IsUnique();
        b.Entity<College>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Department>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Domain.Entities.Program>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Building>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Room>().HasIndex(x => x.Code).IsUnique();
        
        b.Entity<RoomReservation>()
            .HasIndex(r => new { r.RoomId, r.ReservationDate, r.TimeSlotId })
            .IsUnique()
            .HasFilter("[IsCancelled] = 0");

        b.Entity<Course>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Instructor>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Group>().HasIndex(x => x.Code).IsUnique();
        
        b.Entity<TimetableGroupSnapshot>()
            .HasIndex(s => new { s.TimetableId, s.StudentGroupId })
            .IsUnique();
        
        b.Entity<Permission>().HasIndex(x => x.Code).IsUnique();

        b.Entity<RolePermission>()
            .HasIndex(rp => new { rp.Role, rp.PermissionId })
            .IsUnique();

        b.Entity<UserPermissionOverride>()
            .HasIndex(upo => new { upo.UserId, upo.PermissionId })
            .IsUnique();

        b.Entity<ScheduleConflict>(e =>
        {
            e.HasOne(sc => sc.Timetable).WithMany(t => t.Conflicts)
                .HasForeignKey(sc => sc.TimetableId).OnDelete(DeleteBehavior.Cascade);
            
            // Prevent multiple cascade paths
            e.HasOne(sc => sc.AffectedCourse).WithMany()
                .HasForeignKey(sc => sc.AffectedCourseId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.AffectedInstructor).WithMany()
                .HasForeignKey(sc => sc.AffectedInstructorId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.AffectedRoom).WithMany()
                .HasForeignKey(sc => sc.AffectedRoomId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.AffectedGroup).WithMany()
                .HasForeignKey(sc => sc.AffectedGroupId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.AffectedTimeSlot).WithMany()
                .HasForeignKey(sc => sc.AffectedTimeSlotId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.FirstScheduleEntry).WithMany()
                .HasForeignKey(sc => sc.FirstScheduleEntryId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.SecondScheduleEntry).WithMany()
                .HasForeignKey(sc => sc.SecondScheduleEntryId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(sc => sc.ResolvedByUser).WithMany()
                .HasForeignKey(sc => sc.ResolvedByUserId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<TimetableLabSubgroup>(e =>
        {
            e.HasIndex(x => x.TimetableId);
            e.HasIndex(x => x.CourseId);
            e.HasIndex(x => x.OriginalStudentGroupId);
            e.HasIndex(x => x.RecommendedRoomId);
            e.HasIndex(x => new { x.TimetableId, x.CourseId, x.OriginalStudentGroupId });
            e.HasIndex(x => new { x.TimetableId, x.CourseId, x.OriginalStudentGroupId, x.Sequence }).IsUnique();

            e.HasOne(x => x.Timetable).WithMany().HasForeignKey(x => x.TimetableId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Program).WithMany().HasForeignKey(x => x.ProgramId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Semester).WithMany().HasForeignKey(x => x.SemesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OriginalStudentGroup).WithMany().HasForeignKey(x => x.OriginalStudentGroupId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PracticalInstructor).WithMany().HasForeignKey(x => x.PracticalInstructorId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.RecommendedRoom).WithMany().HasForeignKey(x => x.RecommendedRoomId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Department>()
            .HasOne(d => d.College).WithMany(c => c.Departments)
            .HasForeignKey(d => d.CollegeId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Domain.Entities.Program>()
            .HasOne(p => p.Department).WithMany(d => d.Programs)
            .HasForeignKey(p => p.DepartmentId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Room>()
            .HasOne(r => r.BuildingRef).WithMany(b => b.Rooms)
            .HasForeignKey(r => r.BuildingId).OnDelete(DeleteBehavior.SetNull);

    // Removed old Course scalar FKs.


        b.Entity<Instructor>()
            .HasOne(i => i.Department).WithMany()
            .HasForeignKey(i => i.DepartmentId).OnDelete(DeleteBehavior.SetNull);

        b.Entity<InstructorAvailability>()
            .HasOne(a => a.Instructor).WithMany(i => i.Availability)
            .HasForeignKey(a => a.InstructorId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<InstructorAvailability>()
            .HasOne(a => a.TimeSlot).WithMany()
            .HasForeignKey(a => a.TimeSlotId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<InstructorProfileSubmission>()
            .HasOne(s => s.Instructor).WithMany()
            .HasForeignKey(s => s.InstructorId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Group>()
            .HasOne(g => g.Program).WithMany(p => p.Groups)
            .HasForeignKey(g => g.ProgramId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<Group>()
            .HasOne(g => g.Semester).WithMany(s => s.Groups)
            .HasForeignKey(g => g.SemesterId).OnDelete(DeleteBehavior.SetNull);

        b.Entity<Timetable>()
            .HasOne(t => t.Semester).WithMany(s => s.Timetables)
            .HasForeignKey(t => t.SemesterId).OnDelete(DeleteBehavior.Restrict);

        // Timetable → Program (nullable FK, set null on delete)
        b.Entity<Timetable>()
            .HasOne(t => t.Program).WithMany()
            .HasForeignKey(t => t.ProgramId).OnDelete(DeleteBehavior.SetNull);

        b.Entity<Timetable>()
            .Property(t => t.AllowedDays)
            .HasMaxLength(300)
            .HasDefaultValue("Saturday,Sunday,Monday,Tuesday,Wednesday,Thursday");

        b.Entity<ScheduleEntry>()
            .HasOne(e => e.Timetable).WithMany(t => t.Entries)
            .HasForeignKey(e => e.TimetableId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ScheduleEntry>()
            .HasOne(e => e.Course).WithMany().HasForeignKey(e => e.CourseId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ScheduleEntry>()
            .HasOne(e => e.Instructor).WithMany().HasForeignKey(e => e.InstructorId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ScheduleEntry>()
            .HasOne(e => e.Room).WithMany().HasForeignKey(e => e.RoomId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ScheduleEntry>()
            .HasOne(e => e.Group).WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ScheduleEntry>()
            .HasOne(e => e.TimetableLabSubgroup).WithMany().HasForeignKey(e => e.TimetableLabSubgroupId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<ScheduleEntry>()
            .HasOne(e => e.TimeSlot).WithMany().HasForeignKey(e => e.TimeSlotId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<ScheduleEntry>()
            .Property(e => e.DurationMinutes)
            .HasDefaultValue(90);

        b.Entity<GenerationRun>(e =>
        {
            e.HasOne(gr => gr.Timetable).WithMany(t => t.GenerationRuns)
                .HasForeignKey(gr => gr.TimetableId).OnDelete(DeleteBehavior.Restrict);
            e.Property(gr => gr.Status).HasMaxLength(50).HasDefaultValue("Running");
            e.Property(gr => gr.TriggeredByUsername).HasMaxLength(150);
            e.Property(gr => gr.GenerationBehavior).HasMaxLength(100);
            e.HasIndex(gr => new { gr.TimetableId, gr.StartedAt });
        });

        b.Entity<UnscheduledSession>(e =>
        {
            e.HasOne(us => us.GenerationRun).WithMany(gr => gr.UnscheduledSessions)
                .HasForeignKey(us => us.GenerationRunId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(us => us.Timetable).WithMany(t => t.UnscheduledSessions)
                .HasForeignKey(us => us.TimetableId).OnDelete(DeleteBehavior.Restrict);
            e.Property(us => us.CourseCode).HasMaxLength(50);
            e.Property(us => us.CourseName).HasMaxLength(200);
            e.Property(us => us.StudentGroupCode).HasMaxLength(50);
            e.Property(us => us.StudentGroupName).HasMaxLength(200);
            e.Property(us => us.InstructorName).HasMaxLength(200);
            e.Property(us => us.SessionType).HasMaxLength(50).HasDefaultValue("Unknown");
            e.Property(us => us.RequiredRoomType).HasMaxLength(100);
            e.Property(us => us.FailureReasonCode).HasMaxLength(100).HasDefaultValue("Unknown");
            e.Property(us => us.FailureReasonTitle).HasMaxLength(200);
            e.HasIndex(us => new { us.TimetableId, us.GenerationRunId });
            e.HasIndex(us => us.FailureReasonCode);
        });

        b.Entity<Course>()
            .HasOne(c => c.AssignedInstructor).WithMany()
            .HasForeignKey(c => c.AssignedInstructorId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<CourseGroup>()
            .HasOne(cg => cg.Course).WithMany(c => c.CourseGroups)
            .HasForeignKey(cg => cg.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseGroup>()
            .HasOne(cg => cg.Group).WithMany()
            .HasForeignKey(cg => cg.GroupId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseGroup>().HasIndex(cg => new { cg.CourseId, cg.GroupId }).IsUnique();

        b.Entity<CourseProgram>()
            .HasOne(cp => cp.Course).WithMany(c => c.CoursePrograms)
            .HasForeignKey(cp => cp.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseProgram>()
            .HasOne(cp => cp.Program).WithMany(p => p.CoursePrograms)
            .HasForeignKey(cp => cp.ProgramId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseProgram>().HasIndex(cp => new { cp.CourseId, cp.ProgramId }).IsUnique();

        b.Entity<CourseInstructor>()
            .HasOne(ci => ci.Course).WithMany(c => c.CourseInstructors)
            .HasForeignKey(ci => ci.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseInstructor>()
            .HasOne(ci => ci.Instructor).WithMany(i => i.CourseInstructors)
            .HasForeignKey(ci => ci.InstructorId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseInstructor>().HasIndex(ci => new { ci.CourseId, ci.InstructorId, ci.SessionType }).IsUnique();

        b.Entity<CourseCollege>()
            .HasOne(cc => cc.Course).WithMany(c => c.CourseColleges)
            .HasForeignKey(cc => cc.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseCollege>()
            .HasOne(cc => cc.College).WithMany()
            .HasForeignKey(cc => cc.CollegeId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseCollege>().HasIndex(cc => new { cc.CourseId, cc.CollegeId }).IsUnique();

        b.Entity<CourseDepartment>()
            .HasOne(cd => cd.Course).WithMany(c => c.CourseDepartments)
            .HasForeignKey(cd => cd.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseDepartment>()
            .HasOne(cd => cd.Department).WithMany()
            .HasForeignKey(cd => cd.DepartmentId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseDepartment>().HasIndex(cd => new { cd.CourseId, cd.DepartmentId }).IsUnique();

        b.Entity<CourseSemester>()
            .HasOne(cs => cs.Course).WithMany(c => c.CourseSemesters)
            .HasForeignKey(cs => cs.CourseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseSemester>()
            .HasOne(cs => cs.Semester).WithMany()
            .HasForeignKey(cs => cs.SemesterId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CourseSemester>().HasIndex(cs => new { cs.CourseId, cs.SemesterId }).IsUnique();

        b.Entity<ProgramCoursePlanItem>()
            .HasOne(p => p.Course).WithMany(c => c.ProgramCoursePlanItems)
            .HasForeignKey(p => p.CourseId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ProgramCoursePlanItem>()
            .HasOne(p => p.Program).WithMany()
            .HasForeignKey(p => p.ProgramId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ProgramCoursePlanItem>()
            .HasOne(p => p.Semester).WithMany()
            .HasForeignKey(p => p.SemesterId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<ProgramCoursePlanItem>()
            .HasIndex(p => new { p.CourseId, p.ProgramId, p.StudyYear, p.SemesterId })
            .IsUnique();

        b.Entity<TimetableApprovalRequest>()
            .HasOne(r => r.Timetable)
            .WithMany()
            .HasForeignKey(r => r.TimetableId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Entity<TimetableApprovalRequest>()
            .HasOne(r => r.SubmittedByUser)
            .WithMany()
            .HasForeignKey(r => r.SubmittedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Entity<TimetableApprovalRequest>()
            .HasIndex(r => r.TimetableId)
            .HasDatabaseName("IX_TimetableApprovalRequests_TimetableId");

        b.Entity<TimetableApprovalRequest>()
            .HasIndex(r => r.TimetableId)
            .IsUnique()
            .HasFilter("[IsActive] = 1")
            .HasDatabaseName("IX_TimetableApprovalRequests_ActiveTimetable");

        b.Entity<TimetableApprovalRequest>()
            .HasIndex(r => new { r.TimetableId, r.SubmissionNumber })
            .IsUnique();

        b.Entity<TimetableApprovalDecision>()
            .HasOne(d => d.ApprovalRequest)
            .WithMany(r => r.Decisions)
            .HasForeignKey(d => d.ApprovalRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        b.Entity<TimetableApprovalDecision>()
            .HasOne(d => d.Timetable)
            .WithMany()
            .HasForeignKey(d => d.TimetableId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Entity<TimetableApprovalDecision>()
            .HasOne(d => d.ApproverUser)
            .WithMany()
            .HasForeignKey(d => d.ApproverUserId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Entity<TimetableApprovalDecision>()
            .HasIndex(d => new { d.ApprovalRequestId, d.RequiredRoleKey })
            .IsUnique();

        b.Entity<TimetableApprovalDecision>()
            .HasIndex(d => d.TimetableId);

        // Timetable Scanner Performance Indexes
        b.Entity<ScheduleEntry>()
            .HasIndex(e => e.TimetableId);
        b.Entity<ScheduleEntry>()
            .HasIndex(e => new { e.RoomId, e.Day, e.TimeSlotId });
        b.Entity<ScheduleEntry>()
            .HasIndex(e => new { e.InstructorId, e.Day, e.TimeSlotId });
        b.Entity<ScheduleEntry>()
            .HasIndex(e => new { e.GroupId, e.Day, e.TimeSlotId });
        b.Entity<ScheduleEntry>()
            .HasIndex(e => new { e.TimetableLabSubgroupId, e.Day, e.TimeSlotId });

        b.Entity<ScheduleConflict>()
            .HasIndex(c => c.TimetableId);
        b.Entity<ScheduleConflict>()
            .HasIndex(c => new { c.TimetableId, c.Severity });
        b.Entity<ScheduleConflict>()
            .HasIndex(c => new { c.TimetableId, c.ConflictType });

        b.Entity<UnscheduledSession>()
            .HasIndex(u => u.TimetableId);

        b.Entity<Timetable>()
            .HasIndex(t => t.Status);
        b.Entity<Timetable>()
            .HasIndex(t => t.SemesterId);
        b.Entity<Timetable>()
            .HasIndex(t => t.ProgramId);
        b.Entity<Timetable>()
            .HasIndex(t => t.StudyYear);
        b.Entity<Timetable>()
            .HasIndex(t => t.IsHealthStale);
        b.Entity<Timetable>()
            .HasIndex(t => t.HealthStatus);
    }
}

