using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Infrastructure.Data;

public static class PermissionSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        var permissionsToSeed = new List<Permission>
        {
            // Dashboard
            new Permission { Category = "Dashboard", Code = "Dashboard.View", Name = "View Dashboard" },

            // Timetables
            new Permission { Category = "Timetables", Code = "Timetables.View", Name = "View Timetables" },
            new Permission { Category = "Timetables", Code = "Timetables.Create", Name = "Create Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Edit", Name = "Edit Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Delete", Name = "Delete Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Generate", Name = "Generate Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Regenerate", Name = "Regenerate Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.ManualEdit", Name = "Manual Edit Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Publish", Name = "Publish Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.SubmitForApproval", Name = "Submit Timetable For Approval" },
            new Permission { Category = "Timetables", Code = "Timetables.ViewApprovalMatrix", Name = "View Approval Matrix" },
            new Permission { Category = "Timetables", Code = "Timetables.ReviewApproval", Name = "Review Approval" },
            new Permission { Category = "Timetables", Code = "Timetables.Approve", Name = "Approve Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Reject", Name = "Reject Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.PublishApproved", Name = "Publish Approved Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.Print", Name = "Print Timetable" },
            new Permission { Category = "Timetables", Code = "Timetables.ViewConflicts", Name = "View Conflicts" },
            new Permission { Category = "Timetables", Code = "Timetables.DetectConflicts", Name = "Detect Conflicts" },
            new Permission { Category = "Timetables", Code = "Timetables.ResolveConflicts", Name = "Resolve Conflicts" },
            new Permission { Category = "Timetables", Code = "Timetables.IgnoreConflicts", Name = "Ignore Conflicts" },
            new Permission { Category = "Timetables", Code = "Timetables.ViewActivityHistory", Name = "View Activity History" },

            // Colleges
            new Permission { Category = "Colleges", Code = "Colleges.View", Name = "View Colleges" },
            new Permission { Category = "Colleges", Code = "Colleges.Create", Name = "Create College" },
            new Permission { Category = "Colleges", Code = "Colleges.Edit", Name = "Edit College" },
            new Permission { Category = "Colleges", Code = "Colleges.Delete", Name = "Delete College" },
            new Permission { Category = "Colleges", Code = "Colleges.Unlink", Name = "Unlink College" },
            new Permission { Category = "Colleges", Code = "Colleges.ToggleActive", Name = "Toggle College Active" },
            new Permission { Category = "Colleges", Code = "Colleges.ViewDetails", Name = "View College Details" },

            // Departments
            new Permission { Category = "Departments", Code = "Departments.View", Name = "View Departments" },
            new Permission { Category = "Departments", Code = "Departments.Create", Name = "Create Department" },
            new Permission { Category = "Departments", Code = "Departments.Edit", Name = "Edit Department" },
            new Permission { Category = "Departments", Code = "Departments.Delete", Name = "Delete Department" },
            new Permission { Category = "Departments", Code = "Departments.Unlink", Name = "Unlink Department" },
            new Permission { Category = "Departments", Code = "Departments.ToggleActive", Name = "Toggle Department Active" },
            new Permission { Category = "Departments", Code = "Departments.ViewDetails", Name = "View Department Details" },

            // Programs
            new Permission { Category = "Programs", Code = "Programs.View", Name = "View Programs" },
            new Permission { Category = "Programs", Code = "Programs.Create", Name = "Create Program" },
            new Permission { Category = "Programs", Code = "Programs.Edit", Name = "Edit Program" },
            new Permission { Category = "Programs", Code = "Programs.Delete", Name = "Delete Program" },
            new Permission { Category = "Programs", Code = "Programs.Unlink", Name = "Unlink Program" },
            new Permission { Category = "Programs", Code = "Programs.ToggleActive", Name = "Toggle Program Active" },
            new Permission { Category = "Programs", Code = "Programs.ViewDetails", Name = "View Program Details" },

            // Courses
            new Permission { Category = "Courses", Code = "Courses.View", Name = "View Courses" },
            new Permission { Category = "Courses", Code = "Courses.Create", Name = "Create Course" },
            new Permission { Category = "Courses", Code = "Courses.Edit", Name = "Edit Course" },
            new Permission { Category = "Courses", Code = "Courses.Delete", Name = "Delete Course" },
            new Permission { Category = "Courses", Code = "Courses.Unlink", Name = "Unlink Course" },
            new Permission { Category = "Courses", Code = "Courses.ToggleActive", Name = "Toggle Course Active" },
            new Permission { Category = "Courses", Code = "Courses.ViewDetails", Name = "View Course Details" },
            new Permission { Category = "Courses", Code = "Courses.AssignPrograms", Name = "Assign Course Programs" },
            new Permission { Category = "Courses", Code = "Courses.AssignGroups", Name = "Assign Course Groups" },
            new Permission { Category = "Courses", Code = "Courses.AssignInstructor", Name = "Assign Course Instructor" },

            // Instructors
            new Permission { Category = "Instructors", Code = "Instructors.View", Name = "View Instructors" },
            new Permission { Category = "Instructors", Code = "Instructors.Create", Name = "Create Instructor" },
            new Permission { Category = "Instructors", Code = "Instructors.Invite", Name = "Invite Instructor" },
            new Permission { Category = "Instructors", Code = "Instructors.Edit", Name = "Edit Instructor" },
            new Permission { Category = "Instructors", Code = "Instructors.Delete", Name = "Delete Instructor" },
            new Permission { Category = "Instructors", Code = "Instructors.Unlink", Name = "Unlink Instructor" },
            new Permission { Category = "Instructors", Code = "Instructors.ToggleActive", Name = "Toggle Instructor Active" },
            new Permission { Category = "Instructors", Code = "Instructors.ViewDetails", Name = "View Instructor Details" },

            // Instructor Availability
            new Permission { Category = "Instructor Availability", Code = "InstructorAvailability.View", Name = "View Instructor Availability" },
            new Permission { Category = "Instructor Availability", Code = "InstructorAvailability.Edit", Name = "Edit Instructor Availability" },
            new Permission { Category = "Instructor Availability", Code = "InstructorAvailability.ReviewSubmission", Name = "Review Instructor Submission" },

            // Student Groups
            new Permission { Category = "Student Groups", Code = "StudentGroups.View", Name = "View Student Groups" },
            new Permission { Category = "Student Groups", Code = "StudentGroups.Create", Name = "Create Student Group" },
            new Permission { Category = "Student Groups", Code = "StudentGroups.Edit", Name = "Edit Student Group" },
            new Permission { Category = "Student Groups", Code = "StudentGroups.Delete", Name = "Delete Student Group" },
            new Permission { Category = "Student Groups", Code = "StudentGroups.Unlink", Name = "Unlink Student Group" },
            new Permission { Category = "Student Groups", Code = "StudentGroups.ToggleActive", Name = "Toggle Student Group Active" },
            new Permission { Category = "Student Groups", Code = "StudentGroups.ViewDetails", Name = "View Student Group Details" },

            // Rooms
            new Permission { Category = "Rooms", Code = "Rooms.View", Name = "View Rooms" },
            new Permission { Category = "Rooms", Code = "Rooms.Create", Name = "Create Room" },
            new Permission { Category = "Rooms", Code = "Rooms.Edit", Name = "Edit Room" },
            new Permission { Category = "Rooms", Code = "Rooms.Delete", Name = "Delete Room" },
            new Permission { Category = "Rooms", Code = "Rooms.Unlink", Name = "Unlink Room" },
            new Permission { Category = "Rooms", Code = "Rooms.ToggleActive", Name = "Toggle Room Active" },
            new Permission { Category = "Rooms", Code = "Rooms.ViewDetails", Name = "View Room Details" },
            new Permission { Category = "Rooms", Code = "Rooms.ViewTableMode", Name = "View Rooms Table Mode" },
            new Permission { Category = "Rooms", Code = "Rooms.ViewBuildingMode", Name = "View Rooms Building Mode" },
            new Permission { Category = "Rooms", Code = "Rooms.Reserve", Name = "Reserve Room" },

            // Buildings
            new Permission { Category = "Buildings", Code = "Buildings.View", Name = "View Buildings" },
            new Permission { Category = "Buildings", Code = "Buildings.Create", Name = "Create Building" },
            new Permission { Category = "Buildings", Code = "Buildings.Edit", Name = "Edit Building" },
            new Permission { Category = "Buildings", Code = "Buildings.Delete", Name = "Delete Building" },
            new Permission { Category = "Buildings", Code = "Buildings.ToggleActive", Name = "Toggle Building Active" },

            // Semesters
            new Permission { Category = "Semesters", Code = "Semesters.View", Name = "View Semesters" },
            new Permission { Category = "Semesters", Code = "Semesters.Create", Name = "Create Semester" },
            new Permission { Category = "Semesters", Code = "Semesters.Edit", Name = "Edit Semester" },
            new Permission { Category = "Semesters", Code = "Semesters.Delete", Name = "Delete Semester" },
            new Permission { Category = "Semesters", Code = "Semesters.ToggleActive", Name = "Toggle Semester Active" },
            new Permission { Category = "Semesters", Code = "Semesters.SetCurrent", Name = "Set Current Semester" },

            // Time Slots
            new Permission { Category = "Time Slots", Code = "TimeSlots.View", Name = "View Time Slots" },
            new Permission { Category = "Time Slots", Code = "TimeSlots.Create", Name = "Create Time Slot" },
            new Permission { Category = "Time Slots", Code = "TimeSlots.Edit", Name = "Edit Time Slot" },
            new Permission { Category = "Time Slots", Code = "TimeSlots.Delete", Name = "Delete Time Slot" },
            new Permission { Category = "Time Slots", Code = "TimeSlots.ToggleActive", Name = "Toggle Time Slot Active" },

            // Users & Roles
            new Permission { Category = "Users & Roles", Code = "Users.View", Name = "View Users" },
            new Permission { Category = "Users & Roles", Code = "Users.Create", Name = "Create User" },
            new Permission { Category = "Users & Roles", Code = "Users.Edit", Name = "Edit User" },
            new Permission { Category = "Users & Roles", Code = "Users.Delete", Name = "Delete User" },
            new Permission { Category = "Users & Roles", Code = "Users.ToggleActive", Name = "Toggle User Active" },
            new Permission { Category = "Users & Roles", Code = "Users.ResetPassword", Name = "Reset User Password" },
            new Permission { Category = "Users & Roles", Code = "Users.AssignRole", Name = "Assign User Role" },
            new Permission { Category = "Users & Roles", Code = "Users.ManagePermissions", Name = "Manage User Permissions" },

            // Settings
            new Permission { Category = "Settings", Code = "Settings.View", Name = "View Settings" },
            new Permission { Category = "Settings", Code = "Settings.Edit", Name = "Edit Settings" },
            new Permission { Category = "Settings", Code = "Settings.ManageBuildings", Name = "Manage Buildings From Settings" },
            new Permission { Category = "Settings", Code = "Settings.ManageUsers", Name = "Manage Users From Settings" },

            // Language Switch
            new Permission { Category = "Language Switch", Code = "LanguageSwitch.Switch", Name = "Switch Language" },
            
            // Activity Logs
            new Permission { Category = "Activity Logs", Code = "ActivityLogs.View", Name = "View Activity Logs" },
            new Permission { Category = "Activity Logs", Code = "ActivityLogs.ViewDetails", Name = "View Activity Log Details" },
            new Permission { Category = "Activity Logs", Code = "ActivityLogs.DeleteOldLogs", Name = "Delete Old Activity Logs" }
        };

        var oldGlobalUnlink = await db.Permissions.FirstOrDefaultAsync(p => p.Code == "Global.UnlinkData");
        if (oldGlobalUnlink != null)
        {
            db.Permissions.Remove(oldGlobalUnlink);
            await db.SaveChangesAsync();
        }

        var existingCodes = await db.Permissions.Select(p => p.Code).ToListAsync();
        foreach (var p in permissionsToSeed)
        {
            if (!existingCodes.Contains(p.Code))
            {
                db.Permissions.Add(p);
            }
        }
        await db.SaveChangesAsync();

        var allPermissions = await db.Permissions.ToListAsync();

        // ----------------------------------------------------
        // Role: System Administrator (All true)
        // ----------------------------------------------------
        var existingSysAdminPerms = await db.RolePermissions
            .Where(rp => rp.Role == UserRole.SystemAdministrator)
            .Select(rp => rp.Permission!.Code)
            .ToListAsync();

        foreach (var p in allPermissions)
        {
            if (!existingSysAdminPerms.Contains(p.Code))
            {
                db.RolePermissions.Add(new RolePermission
                {
                    Role = UserRole.SystemAdministrator,
                    PermissionId = p.Id,
                    IsAllowed = true
                });
            }
        }

        // ----------------------------------------------------
        // Role: Academic Coordinator
        // ----------------------------------------------------
        var coordAllowedCodes = new HashSet<string>
        {
            "Dashboard.View",
            "Timetables.View", "Timetables.Create", "Timetables.Edit", "Timetables.Generate", "Timetables.Regenerate", "Timetables.ManualEdit", "Timetables.Print",
            "Timetables.SubmitForApproval", "Timetables.ViewApprovalMatrix", "Timetables.PublishApproved",
            "Timetables.ViewConflicts", "Timetables.DetectConflicts", "Timetables.ResolveConflicts", "Timetables.IgnoreConflicts", "Timetables.ViewActivityHistory",
            "Colleges.View", "Colleges.ViewDetails",
            "Departments.View", "Departments.ViewDetails",
            "Programs.View", "Programs.Create", "Programs.Edit", "Programs.ToggleActive", "Programs.ViewDetails",
            "Courses.View", "Courses.Create", "Courses.Edit", "Courses.ToggleActive", "Courses.ViewDetails", "Courses.AssignPrograms", "Courses.AssignGroups", "Courses.AssignInstructor",
            "Instructors.View", "Instructors.Create", "Instructors.Invite", "Instructors.Edit", "Instructors.ToggleActive", "Instructors.ViewDetails",
            "InstructorAvailability.View", "InstructorAvailability.Edit", "InstructorAvailability.ReviewSubmission",
            "StudentGroups.View", "StudentGroups.Create", "StudentGroups.Edit", "StudentGroups.ToggleActive", "StudentGroups.ViewDetails",
            "Rooms.View", "Rooms.Create", "Rooms.Edit", "Rooms.ToggleActive", "Rooms.ViewDetails", "Rooms.ViewTableMode", "Rooms.ViewBuildingMode", "Rooms.Reserve",
            "Buildings.View", "Buildings.Create", "Buildings.Edit", "Buildings.ToggleActive",
            "Semesters.View", "Semesters.Create", "Semesters.Edit", "Semesters.ToggleActive", "Semesters.SetCurrent",
            "TimeSlots.View", "TimeSlots.Create", "TimeSlots.Edit", "TimeSlots.ToggleActive",
            "Settings.View",
            "LanguageSwitch.Switch"
        };

        var existingCoordPerms = await db.RolePermissions
            .Where(rp => rp.Role == UserRole.AcademicCoordinator)
            .Select(rp => rp.Permission!.Code)
            .ToListAsync();

        foreach (var p in allPermissions)
        {
            if (!existingCoordPerms.Contains(p.Code))
            {
                db.RolePermissions.Add(new RolePermission
                {
                    Role = UserRole.AcademicCoordinator,
                    PermissionId = p.Id,
                    IsAllowed = coordAllowedCodes.Contains(p.Code)
                });
            }
        }

        // ----------------------------------------------------
        // Roles: Dean of Faculty, Head of Department, Quality Officer
        // ----------------------------------------------------
        var approvalRolesAllowedCodes = new HashSet<string>
        {
            "Dashboard.View",
            "Timetables.View", "Timetables.ReviewApproval", "Timetables.Approve", "Timetables.Reject", "Timetables.Print", "Timetables.ViewConflicts", "Timetables.ViewActivityHistory",
            "Colleges.View", "Colleges.ViewDetails",
            "Departments.View", "Departments.ViewDetails",
            "Programs.View", "Programs.ViewDetails",
            "Courses.View", "Courses.ViewDetails",
            "Instructors.View", "Instructors.ViewDetails",
            "InstructorAvailability.View",
            "StudentGroups.View", "StudentGroups.ViewDetails",
            "Rooms.View", "Rooms.ViewDetails", "Rooms.ViewTableMode", "Rooms.ViewBuildingMode",
            "Buildings.View",
            "Semesters.View",
            "TimeSlots.View",
            "LanguageSwitch.Switch"
        };

        var approvalRoles = new[] { UserRole.DeanOfFaculty, UserRole.HeadOfDepartment, UserRole.QualityOfficer };
        
        foreach (var role in approvalRoles)
        {
            var existingRolePerms = await db.RolePermissions
                .Where(rp => rp.Role == role)
                .Select(rp => rp.Permission!.Code)
                .ToListAsync();

            foreach (var p in allPermissions)
            {
                if (!existingRolePerms.Contains(p.Code))
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        Role = role,
                        PermissionId = p.Id,
                        IsAllowed = approvalRolesAllowedCodes.Contains(p.Code)
                    });
                }
            }
        }

        await db.SaveChangesAsync();
    }
}


