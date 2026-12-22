using System.Security.Claims;
using AttendanceMonitoringSystem.Business.Ports;
using AttendanceMonitoringSystem.Domain.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceMonitoringSystem.Adapters.Web.Controllers;

public class AccountController : Controller
{
    private readonly IAttendanceGateway _gateway;

    public AccountController(IAttendanceGateway gateway)
    {
        _gateway = gateway;
    }

    // Show the login form, or redirect straight to the user's home page if already signed in.
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleHome();

        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    // Verify credentials, issue an auth cookie with role claims, and redirect safely.
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, string? returnUrl = null)
    {
        // Look up the account by email (returns null if the input is blank).
        var user = string.IsNullOrWhiteSpace(email)
            ? null
            : await _gateway.GetUserByEmailAsync(email);

        // Return the same generic error for unknown emails and wrong passwords (PoC uses plain-text comparison).
        if (user is null || user.PasswordHash != password)
        {
            ViewBag.Error = "Invalid email address or password.";
            ViewBag.Email = email;
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // Build the user's claims (individual facts stored inside the auth cookie).
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email)
        };

        // Add one role claim per assigned role (supports dual-role staff such as Tutor + ModuleLeader).
        foreach (var role in user.Roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role.RoleName));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);   // ID card holding claims + auth scheme ("cookie").
        var principal = new ClaimsPrincipal(identity);                                                  // Signed-in user carrying that ID card (later exposed as Controller.User).
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);    // Encrypt principal into the auth cookie.

        // Only allow local returnUrl paths to block open-redirect attacks (redirecting users to a phishing site after login).
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToRoleHome(principal);
    }

    // Clear the auth cookie and return to the login page.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    // Show the 403 Access Denied page.
    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // Render the styled error page for HTTP status codes such as 404.
    [HttpGet]
    [AllowAnonymous]
    public IActionResult StatusError(int code = 404)
    {
        ViewBag.StatusCode = code;
        return View();
    }

    // Render the styled 500 error page for unhandled exceptions.
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Error()
    {
        ViewBag.StatusCode = 500;
        return View("StatusError");
    }

    // Send the signed-in user to the default landing page for their highest-priority role.
    private IActionResult RedirectToRoleHome(ClaimsPrincipal? principal = null)
    {
        var p = principal ?? User;
        if (p.IsInRole(AppRoles.Student))
            return RedirectToAction("CheckIn", "Attendance");
        if (p.IsInRole(AppRoles.Tutor))
            return RedirectToAction("Today", "Tutor");
        if (p.IsInRole(AppRoles.ModuleLeader))
            return RedirectToAction("Modules", "ModuleLeader");
        return RedirectToAction(nameof(Login));
    }
}
