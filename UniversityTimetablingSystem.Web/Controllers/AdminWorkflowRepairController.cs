using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;

namespace UniversityTimetablingSystem.Web.Controllers;

[Authorize(Roles = "SystemAdministrator")]
[Route("Admin/WorkflowRepair")]
public class AdminWorkflowRepairController : Controller
{
    private readonly AppDbContext _db;

    public AdminWorkflowRepairController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunRepair()
    {
        int processedCount = 0;
        int fixedCount = 0;
        int anomalyCount = 0;

        var activeRequests = await _db.TimetableApprovalRequests
            .Include(r => r.Decisions)
            .Include(r => r.Timetable)
            .Where(r => r.IsActive)
            .ToListAsync();

        foreach (var req in activeRequests)
        {
            processedCount++;

            var head = req.Decisions.FirstOrDefault(d => d.RequiredRoleKey == ApprovalRoleKey.HeadOfDepartment);
            var quality = req.Decisions.FirstOrDefault(d => d.RequiredRoleKey == ApprovalRoleKey.QualityOfficer);
            var dean = req.Decisions.FirstOrDefault(d => d.RequiredRoleKey == ApprovalRoleKey.DeanOfFaculty);

            if (head == null || quality == null || dean == null)
            {
                anomalyCount++;
                continue;
            }

            if (head.Decision == ApprovalDecisionStatus.Pending && 
                quality.Decision == ApprovalDecisionStatus.Pending && 
                dean.Decision == ApprovalDecisionStatus.Pending)
            {
                quality.Decision = ApprovalDecisionStatus.Waiting;
                dean.Decision = ApprovalDecisionStatus.Waiting;
                fixedCount++;
            }
            else if (head.Decision == ApprovalDecisionStatus.Approved &&
                     quality.Decision == ApprovalDecisionStatus.Pending &&
                     dean.Decision == ApprovalDecisionStatus.Pending)
            {
                dean.Decision = ApprovalDecisionStatus.Waiting;
                fixedCount++;
            }
            else if (head.Decision == ApprovalDecisionStatus.Approved &&
                     quality.Decision == ApprovalDecisionStatus.Approved &&
                     dean.Decision == ApprovalDecisionStatus.Approved)
            {
            }
            else if (head.Decision == ApprovalDecisionStatus.Rejected ||
                     quality.Decision == ApprovalDecisionStatus.Rejected ||
                     dean.Decision == ApprovalDecisionStatus.Rejected)
            {
            }
            else if (head.Decision == ApprovalDecisionStatus.Approved &&
                     quality.Decision == ApprovalDecisionStatus.Approved &&
                     dean.Decision == ApprovalDecisionStatus.Pending)
            {
            }
            else
            {
                anomalyCount++;
            }
        }

        if (fixedCount > 0)
        {
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = $"Repair completed. Processed: {processedCount}, Fixed: {fixedCount}, Anomalies (skipped): {anomalyCount}";
        return RedirectToAction(nameof(Index), "Dashboard");
    }
}
