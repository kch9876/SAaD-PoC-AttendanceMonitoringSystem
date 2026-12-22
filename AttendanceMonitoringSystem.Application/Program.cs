using AttendanceMonitoringSystem.Adapters.Persistence;
using AttendanceMonitoringSystem.Adapters.Web.Authorization;
using AttendanceMonitoringSystem.Adapters.Web.Controllers;
using AttendanceMonitoringSystem.Business.Ports;
using AttendanceMonitoringSystem.Business.Services;
using AttendanceMonitoringSystem.Business.Strategies;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Use the configured SQLite connection string, or fall back to a local file for the PoC.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=attendance_poc.db";

// Register EF Core with SQLite and an in-memory cache (used for PIN -> session lookups).
builder.Services.AddDbContext<AttendanceDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddMemoryCache();

// Dependency injection: wire Business interfaces to concrete adapters and services.
builder.Services.AddScoped<IAttendanceGateway, EfAttendanceGateway>();
builder.Services.AddScoped<ICheckInStrategy, PinCheckInStrategy>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddScoped<IAuthorizationHandler, SessionAccessAuthorizationHandler>();

// Configure cookie-based authentication and redirect paths (returning raw 401/403 for /api requests).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

// Register MVC controllers and Razor views from the Adapters.Web project.
builder.Services.AddControllersWithViews()
    .AddApplicationPart(typeof(AccountController).Assembly);

var app = builder.Build();

// Ensure the SQLite database exists and seed demo data on startup (does not wipe existing rows).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();
    await PoCDataSeeder.SeedAsync(db);
}

// Use styled error pages in production and for non-success HTTP status codes (e.g., 404).
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Account/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Account/StatusError", "?code={0}");

// HTTP request middleware pipeline (order matters: authenticate before authorising).
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Default route sends visitors to /Account/Login.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();

public partial class Program;
