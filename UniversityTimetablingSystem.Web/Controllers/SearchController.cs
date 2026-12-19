using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Infrastructure.Services;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class SearchController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPermissionService _permissionService;

    public SearchController(AppDbContext db, IPermissionService permissionService)
    {
        _db = db;
        _permissionService = permissionService;
    }

    [HttpGet("Search/Global")]
    public async Task<IActionResult> GlobalSearch(string term)
    {
        if (string.IsNullOrWhiteSpace(term) || term.Length < 2)
            return Json(new object[] { });

        var uid = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var u) ? u : 0;
        var termLower = term.ToLower();

        var results = new List<object>();

        // Check Permissions
        bool canViewCourses = await _permissionService.HasPermissionAsync(uid, "Courses.View");
        bool canViewRooms = await _permissionService.HasPermissionAsync(uid, "Rooms.View");
        bool canViewDepts = await _permissionService.HasPermissionAsync(uid, "Departments.View");
        bool canViewInstructors = await _permissionService.HasPermissionAsync(uid, "Instructors.View");
        bool canViewGroups = await _permissionService.HasPermissionAsync(uid, "StudentGroups.View");

        // 1. Courses
        if (canViewCourses)
        {
            var courses = await _db.Courses.AsNoTracking()
                .Where(c => c.Code.ToLower().Contains(termLower) || c.NameEn.ToLower().Contains(termLower) || c.NameAr.ToLower().Contains(termLower))
                .Select(c => new
                {
                    id = c.Id,
                    type = "Course",
                    code = c.Code,
                    title = c.NameEn,
                    subtitle = c.CoursePrograms.FirstOrDefault() != null ? c.CoursePrograms.FirstOrDefault()!.Program!.NameEn : "",
                    url = $"/Courses?highlightId={c.Id}"
                })
                .Take(4)
                .ToListAsync();
            results.AddRange(courses);
        }

        // 2. Rooms
        if (canViewRooms)
        {
            var rooms = await _db.Rooms.AsNoTracking()
                .Where(r => r.Code.ToLower().Contains(termLower) || r.Name.ToLower().Contains(termLower) || (!string.IsNullOrEmpty(r.RoomNumber) && r.RoomNumber.ToLower().Contains(termLower)))
                .Select(r => new
                {
                    id = r.Id,
                    type = "Room",
                    code = r.Code,
                    title = r.Name,
                    subtitle = r.Building ?? "",
                    url = $"/Rooms?highlightId={r.Id}"
                })
                .Take(4)
                .ToListAsync();
            results.AddRange(rooms);
        }

        // 3. Departments
        if (canViewDepts)
        {
            var depts = await _db.Departments.AsNoTracking()
                .Where(d => d.Code.ToLower().Contains(termLower) || d.NameEn.ToLower().Contains(termLower) || d.NameAr.ToLower().Contains(termLower))
                .Select(d => new
                {
                    id = d.Id,
                    type = "Department",
                    code = d.Code,
                    title = d.NameEn,
                    subtitle = d.College != null ? d.College.NameEn : "",
                    url = $"/Departments?highlightId={d.Id}"
                })
                .Take(3)
                .ToListAsync();
            results.AddRange(depts);
        }

        // 4. Instructors
        if (canViewInstructors)
        {
            var instructors = await _db.Instructors.AsNoTracking()
                .Where(i => i.Code.ToLower().Contains(termLower) || i.NameEn.ToLower().Contains(termLower) || i.NameAr.ToLower().Contains(termLower) || (!string.IsNullOrEmpty(i.Email) && i.Email.ToLower().Contains(termLower)))
                .Select(i => new
                {
                    id = i.Id,
                    type = "Instructor",
                    code = i.Code,
                    title = i.NameEn,
                    subtitle = i.Department != null ? i.Department.NameEn : "",
                    url = $"/Instructors?highlightId={i.Id}"
                })
                .Take(3)
                .ToListAsync();
            results.AddRange(instructors);
        }

        // 5. Student Groups
        if (canViewGroups)
        {
            var groups = await _db.Groups.AsNoTracking()
                .Where(g => g.Code.ToLower().Contains(termLower) || g.Name.ToLower().Contains(termLower))
                .Select(g => new
                {
                    id = g.Id,
                    type = "Student Group",
                    code = g.Code,
                    title = g.Name,
                    subtitle = g.Program != null ? g.Program.NameEn : "",
                    url = $"/Groups?highlightId={g.Id}"
                })
                .Take(4)
                .ToListAsync();
            results.AddRange(groups);
        }

        // Limit overall results to 10 max
        var finalResults = results.Take(10).ToList();

        return Json(finalResults);
    }
}
