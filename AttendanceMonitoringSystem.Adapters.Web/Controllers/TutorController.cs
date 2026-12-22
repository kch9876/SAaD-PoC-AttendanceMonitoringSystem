using System.Security.Claims;
using AttendanceMonitoringSystem.Adapters.Web.Authorization;
using AttendanceMonitoringSystem.Business.Services;
using AttendanceMonitoringSystem.Domain.Entities;
using AttendanceMonitoringSystem.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceMonitoringSystem.Adapters.Web.Controllers;

[Authorize(Roles = AppRoles.Tutor)]
public class TutorController : Controller
{
    private readonly AttendanceService _service;
    private readonly IAuthorizationService _authService;

    public TutorController(AttendanceService service, IAuthorizationService authService)
    {
        _service = service;
        _authService = authService;
    }

    // Show the tutor's scheduled sessions for today.
    [HttpGet]
    public async Task<IActionResult> Today()
    {
        var (today, _) = await _service.GetTutorSessionsAsync(GetCurrentUserId(), DateTime.UtcNow);
        return View(today);
    }

    // Show past sessions taught by this tutor, optionally filtered by module text.
    [HttpGet]
    public async Task<IActionResult> History(string? moduleFilter = null)
    {
        var (_, historical) = await _service.GetTutorSessionsAsync(GetCurrentUserId(), DateTime.UtcNow);
        // Apply optional module text filter (case-insensitive) in memory.
        if (!string.IsNullOrWhiteSpace(moduleFilter))
        {
            historical = historical
                .Where(s => s.ClassTitle.Contains(moduleFilter, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        ViewBag.ModuleFilter = moduleFilter;
        return View(historical);
    }

    // Open the class register after confirming this tutor is assigned to the session.
    [HttpGet]
    public async Task<IActionResult> Register(int id, int? selectedStudentId = null)
    {
        var auth = await _authService.AuthorizeAsync(User, new SessionResource(id), new TutorSessionRequirement());
        if (!auth.Succeeded) // Ownership check: block tutors from opening another tutor's session (403).
            return Forbid();

        var register = await _service.GetSessionRegisterAsync(id);
        if (register is null) // Resource check: session ID does not exist (404).
            return NotFound();

        ViewBag.SelectedStudentId = selectedStudentId;
        return View(register);
    }

    // Validate ownership and mandatory reason, then save a manual override and audit log entry.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Override(
        int id,
        int studentId,
        AttendanceStatus newStatus,
        string reason,
        string? notes)
    {
        var auth = await _authService.AuthorizeAsync(User, new SessionResource(id), new TutorSessionRequirement());
        if (!auth.Succeeded) // Ownership check: block tutors from overriding another tutor's session (403).
            return Forbid();

        // Validation check: a reason is mandatory before saving an override.
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "A mandatory reason is required to save an attendance override.";
            return RedirectToAction(nameof(Register), new { id, selectedStudentId = studentId });
        }

        await _service.OverrideAsync(
            id, studentId, newStatus, GetCurrentUserId(), reason, notes, DateTime.UtcNow);

        TempData["Success"] = "Attendance updated and recorded in the immutable audit log.";
        return RedirectToAction(nameof(Register), new { id });
    }

    // Show the full-screen PIN display view for projecting in class (ownership checked).
    [HttpGet]
    public async Task<IActionResult> PinDisplay(int id)
    {
        var auth = await _authService.AuthorizeAsync(User, new SessionResource(id), new TutorSessionRequirement());
        if (!auth.Succeeded) // Ownership check: block tutors from projecting another tutor's PIN (403).
            return Forbid();

        var register = await _service.GetSessionRegisterAsync(id);
        if (register is null) // Resource check: session ID does not exist (404).
            return NotFound();

        return View(register);
    }

    private int GetCurrentUserId() =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
