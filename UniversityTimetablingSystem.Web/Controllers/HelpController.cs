using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize]
public class HelpController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
