using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels;

namespace UniversityTimetablingSystem.Web.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly IActivityLogService _audit;
    public AccountController(AppDbContext db, IActivityLogService audit) { _db = db; _audit = audit; }

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == model.Username);
        if (user == null || !SeedData.VerifyPassword(model.Password, user.PasswordHash, user.Salt))
        {
            var isAr = System.Threading.Thread.CurrentThread.CurrentCulture.Name.StartsWith("ar");
            ModelState.AddModelError("", isAr ? "اسم المستخدم أو كلمة المرور غير صحيحة." : "Invalid username or password.");
            if (user != null) {
                await _audit.LogAsync("Auth.LoginFailed", "System", "User", user.Id, user.Username, $"Failed login attempt for {user.Username}");
            }
            return View(model);
        }

        if (!user.IsActive)
        {
            var isAr = System.Threading.Thread.CurrentThread.CurrentCulture.Name.StartsWith("ar");
            ModelState.AddModelError("", isAr ? "هذا الحساب غير مفعل. يرجى التواصل مع الإدارة." : "This account is inactive. Please contact administration.");
            await _audit.LogAsync("Auth.LoginFailed", "System", "User", user.Id, user.Username, $"Attempted login to inactive account {user.Username}");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        await _audit.LogAsync("Auth.Login", "System", "User", user.Id, user.Username, $"User {user.Username} logged in successfully");

        var userPerms = UniversityTimetablingSystem.Web.ViewModels.CurrentUserPermissionsViewModel.FromPrincipal(new ClaimsPrincipal(identity));
        if (userPerms.IsInstructor && !userPerms.IsAdmin && !userPerms.IsAcademicCoordinator && !userPerms.IsHeadOfDepartment && !userPerms.IsDean && !userPerms.IsQualityOfficer)
        {
            return RedirectToAction("Index", "InstructorDashboard");
        }
        else if (userPerms.IsQualityOfficer && !userPerms.IsAdmin && !userPerms.IsAcademicCoordinator)
        {
            return RedirectToAction("MyApprovalQueue", "Timetables");
        }
        else
        {
            return RedirectToAction("Index", "Dashboard");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var uname = User.FindFirstValue(ClaimTypes.Name);
        if (int.TryParse(uidStr, out var uid)) {
            await _audit.LogAsync("Auth.Logout", "System", "User", uid, uname, $"User {uname} logged out");
        }
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var isAr = System.Threading.Thread.CurrentThread.CurrentCulture.Name.StartsWith("ar");
        TempData["SuccessMessage"] = isAr ? "تم تسجيل الخروج بنجاح." : "You have been signed out successfully.";
        return RedirectToAction("Login");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View("~/Views/Shared/Error.cshtml");
    }
}
