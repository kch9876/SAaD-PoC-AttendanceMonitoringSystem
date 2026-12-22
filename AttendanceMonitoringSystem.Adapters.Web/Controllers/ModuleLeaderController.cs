using System.Security.Claims;
using AttendanceMonitoringSystem.Adapters.Web.Authorization;
using AttendanceMonitoringSystem.Business.Services;
using AttendanceMonitoringSystem.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceMonitoringSystem.Adapters.Web.Controllers;

[Authorize(Roles = AppRoles.ModuleLeader)]
public class ModuleLeaderController : Controller
{
    private readonly AttendanceService _service;
    private readonly IAuthorizationService _authService;

    public ModuleLeaderController(AttendanceService service, IAuthorizationService authService)
    {
        _service = service;
        _authService = authService;
    }

    // List every module led by the current user with summary metrics.
    [HttpGet]
    public async Task<IActionResult> Modules()
    {
        var modules = await _service.GetModuleLeaderModulesAsync(GetCurrentUserId(), DateTime.UtcNow);
        return View(modules);
    }

    // Show the cohort compliance summary for a led module, with optional status filter and name search.
    [HttpGet]
    public async Task<IActionResult> Summary(int id, string? statusFilter = null, string? search = null)
    {
        var auth = await _authService.AuthorizeAsync(User, new ModuleResource(id), new ModuleLeaderModuleRequirement());
        if (!auth.Succeeded) // Ownership check: block access if this user does not lead the module (403).
            return Forbid();

        var summary = await _service.GetModuleSummaryAsync(id, DateTime.UtcNow);
        if (summary is null) // Resource check: module ID does not exist (404).
            return NotFound();

        // Filter the student list in memory while keeping overall module summary totals intact.
        var filtered = summary.Students.AsEnumerable();
        if (statusFilter == "compliant") // Only students meeting the 75% threshold.
            filtered = filtered.Where(s => s.IsCompliant);
        else if (statusFilter == "below75") // Only students below the 75% threshold.
            filtered = filtered.Where(s => !s.IsCompliant);
        else if (statusFilter == "escalated") // Only students flagged for 2+ consecutive absent weeks.
            filtered = filtered.Where(s => s.IsEscalated);

        if (!string.IsNullOrWhiteSpace(search)) // Optional student name search (case-insensitive).
            filtered = filtered.Where(s => s.StudentName.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

        ViewBag.StatusFilter = statusFilter;
        ViewBag.Search = search;
        return View(summary with { Students = filtered.ToList() });
    }

    // Show one student's session-by-session history inside a led module (ownership checked).
    [HttpGet]
    public async Task<IActionResult> StudentHistory(int id, int studentId)
    {
        var auth = await _authService.AuthorizeAsync(User, new ModuleResource(id), new ModuleLeaderModuleRequirement());
        if (!auth.Succeeded) // Ownership check: block access if this user does not lead the module (403).
            return Forbid();

        var history = await _service.GetStudentModuleHistoryAsync(id, studentId, DateTime.UtcNow);
        if (history is null) // Resource check: module or student ID does not exist (404).
            return NotFound();

        return View(history);
    }

    private int GetCurrentUserId() =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
