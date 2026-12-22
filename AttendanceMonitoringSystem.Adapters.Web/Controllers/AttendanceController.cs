using Microsoft.Extensions.Hosting;
using System.Security.Claims;
using AttendanceMonitoringSystem.Adapters.Web.Models;
using AttendanceMonitoringSystem.Business.Services;
using AttendanceMonitoringSystem.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceMonitoringSystem.Adapters.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
public class AttendanceController : Controller
{
    private readonly AttendanceService _service;

    public AttendanceController(AttendanceService service)
    {
        _service = service;
    }

    // Show the empty 6-digit PIN entry page.
    [HttpGet]
    public IActionResult CheckIn()
    {
        return View(new CheckInViewModel { FirstName = GetFirstName() });
    }

    // Step 1: validate the entered PIN and re-render CheckIn with the preview or error.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LookupPin(string pin)
    {
        var studentId = GetCurrentUserId();
        var lookup = await _service.LookupSessionByPinAsync(studentId, pin, DateTime.UtcNow);
        return View("CheckIn", new CheckInViewModel
        {
            FirstName = GetFirstName(),
            Pin = (pin ?? string.Empty).Trim(),
            Lookup = lookup
        });
    }

    // Step 2: submit the check-in and show Registered on success, or re-show the lookup error.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(string pin)
    {
        var studentId = GetCurrentUserId();
        var outcome = await _service.CheckInAsync(studentId, pin, DateTime.UtcNow);
        if (outcome.Succeeded)
        {
            return View("Registered", outcome);
        }

        var lookup = await _service.LookupSessionByPinAsync(studentId, pin, DateTime.UtcNow);
        return View("CheckIn", new CheckInViewModel
        {
            FirstName = GetFirstName(),
            Pin = (pin ?? string.Empty).Trim(),
            Lookup = lookup
        });
    }

    // Show the student's overall and per-module attendance percentages.
    [HttpGet]
    public async Task<IActionResult> MySummary()
    {
        var summary = await _service.GetStudentSummaryAsync(GetCurrentUserId(), DateTime.UtcNow);
        return View(summary);
    }

    // Show the student's recent attendance activity (last 14 days).
    [HttpGet]
    public async Task<IActionResult> History()
    {
        var items = await _service.GetStudentRecentActivityAsync(GetCurrentUserId(), DateTime.UtcNow, days: 14);
        ViewBag.FirstName = GetFirstName();
        return View(items);
    }

    // Development-only helper to clear today's live demo check-ins for the current student.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetDemoCheckIns([FromServices] IHostEnvironment env)
    {
        if (!env.IsDevelopment()) return NotFound();
        await _service.ResetStudentLiveCheckInsAsync(GetCurrentUserId(), DateTime.UtcNow);
        return RedirectToAction(nameof(CheckIn));
    }

    private int GetCurrentUserId() =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private string GetFirstName() =>
        (User.Identity?.Name ?? "Student").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Student";
}
