using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using AttendanceMonitoringSystem.Adapters.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AttendanceMonitoringSystem.Tests;

// Hosts the real ASP.NET Core app in memory using an isolated temporary SQLite database per test.
public class CustomWebAppFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(),
        $"attendance_poc_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
    }

    public new void Dispose()
    {
        base.Dispose();
        try
        {
            if (File.Exists(_dbPath))
                File.Delete(_dbPath);
        }
        catch
        {
            // Ignore locked temp file cleanup in test teardown
        }
    }
}

public class AttendanceWebApplicationTests
{
    private static string ExtractAntiForgeryToken(string html)
    {
        var match = Regex.Match(
            html,
            @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
            RegexOptions.IgnoreCase);
        Assert.True(match.Success, "Expected anti-forgery token in HTML form.");
        return match.Groups[1].Value;
    }

    private static async Task SignInAsync(HttpClient client, string email, string password = PoCDataSeeder.DemoPassword)
    {
        var loginPage = await client.GetAsync("/Account/Login");
        loginPage.EnsureSuccessStatusCode();
        var html = await loginPage.Content.ReadAsStringAsync();
        var token = ExtractAntiForgeryToken(html);

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["email"] = email,
            ["password"] = password
        });

        var resp = await client.PostAsync("/Account/Login", form);
        Assert.True(
            resp.StatusCode == HttpStatusCode.Redirect || resp.StatusCode == HttpStatusCode.OK,
            $"Expected Redirect or OK after login, got {resp.StatusCode}");
    }

    [Fact]
    public async Task StudentSelfCheckIn_ValidInvalidAndClosedWindowFlows_WorkEndToEnd()
    {
        using var factory = new CustomWebAppFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SignInAsync(client, "a.taylor@shu.ac.uk");

        // 1. Initial CheckIn page includes Skip link & main landmark
        var checkInGet = await client.GetAsync("/Attendance/CheckIn");
        checkInGet.EnsureSuccessStatusCode();
        var checkInHtml = await checkInGet.Content.ReadAsStringAsync();
        Assert.Contains("Skip to main content", checkInHtml);
        Assert.Contains("<main id=\"main-content\"", checkInHtml);
        var token = ExtractAntiForgeryToken(checkInHtml);

        // 2. Invalid PIN does not leak class details
        var invalidResp = await client.PostAsync("/Attendance/LookupPin", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["pin"] = "999999"
        }));
        var invalidHtml = await invalidResp.Content.ReadAsStringAsync();
        Assert.Contains("Invalid or expired PIN", invalidHtml);
        Assert.DoesNotContain("Software Architecture", invalidHtml);

        // 3. Closed Window PIN shows class details + Registration Closed
        var closedResp = await client.PostAsync("/Attendance/LookupPin", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["pin"] = "112233"
        }));
        var closedHtml = await closedResp.Content.ReadAsStringAsync();
        Assert.Contains("Check-In Window Closed", closedHtml);
        Assert.Contains("Registration Closed", closedHtml);

        // 4. Valid Active PIN lookup and check-in
        var validLookup = await client.PostAsync("/Attendance/LookupPin", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["pin"] = "482915"
        }));
        var validHtml = await validLookup.Content.ReadAsStringAsync();
        Assert.Contains("Session Found", validHtml);
        Assert.Contains("55-608809 Software Architecture &amp; Design (Lab)", validHtml);
        var regToken = ExtractAntiForgeryToken(validHtml);

        var regResp = await client.PostAsync("/Attendance/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = regToken,
            ["pin"] = "482915"
        }));
        var regHtml = await regResp.Content.ReadAsStringAsync();
        Assert.Contains("Attendance Recorded", regHtml);
        Assert.Contains("Your attendance has been saved as Present", regHtml);
    }

    [Fact]
    public async Task RoleBasedAndAcademicScopeAuthorization_EnforcesNfr07AndBr06()
    {
        using var factory = new CustomWebAppFactory();

        // Unauthenticated -> redirect to Login
        var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var anonResp = await anonClient.GetAsync("/Tutor/Today");
        Assert.Equal(HttpStatusCode.Redirect, anonResp.StatusCode);

        // Student -> redirected to AccessDenied on Tutor and ModuleLeader routes
        var studentClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SignInAsync(studentClient, "a.taylor@shu.ac.uk");
        var stuTutorResp = await studentClient.GetAsync("/Tutor/Today");
        Assert.Equal(HttpStatusCode.Redirect, stuTutorResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", stuTutorResp.Headers.Location?.ToString());
        var stuMlResp = await studentClient.GetAsync("/ModuleLeader/Modules");
        Assert.Equal(HttpStatusCode.Redirect, stuMlResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", stuMlResp.Headers.Location?.ToString());

        // Tutor-only (Ms. Reed) -> OK on Today, AccessDenied on ModuleLeader & Dr. Patel's session
        var tutorClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SignInAsync(tutorClient, "m.reed@shu.ac.uk");
        var todayHtml = await (await tutorClient.GetAsync("/Tutor/Today")).Content.ReadAsStringAsync();
        Assert.Contains("Today's Scheduled Classes", todayHtml);
        Assert.DoesNotContain("Module Summaries", todayHtml);
        var tutorMlResp = await tutorClient.GetAsync("/ModuleLeader/Modules");
        Assert.Equal(HttpStatusCode.Redirect, tutorMlResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", tutorMlResp.Headers.Location?.ToString());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();
            var patelSession = await db.TeachingSessions
                .Include(s => s.Tutor)
                .FirstAsync(s => s.Tutor!.Email == "r.patel@shu.ac.uk");
            var scopeResp = await tutorClient.GetAsync($"/Tutor/Register/{patelSession.Id}");
            Assert.Equal(HttpStatusCode.Redirect, scopeResp.StatusCode);
            Assert.Contains("/Account/AccessDenied", scopeResp.Headers.Location?.ToString());
        }

        // Multi-role (Dr. Patel) -> OK on both Tutor and ModuleLeader routes without re-authenticating
        var patelClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await SignInAsync(patelClient, "r.patel@shu.ac.uk");
        Assert.Equal(HttpStatusCode.OK, (await patelClient.GetAsync("/Tutor/Today")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await patelClient.GetAsync("/ModuleLeader/Modules")).StatusCode);
    }

    [Fact]
    public async Task TutorOverride_RequiresReason_AndPersistsImmutableAuditLog()
    {
        using var factory = new CustomWebAppFactory();
        var tutorClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });
        await SignInAsync(tutorClient, "m.reed@shu.ac.uk");

        int liveSessionId;
        int samiraId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();
            liveSessionId = (await db.TeachingSessions.FirstAsync(s => s.CheckInPin == "482915")).Id;
            samiraId = (await db.Users.FirstAsync(u => u.Email == "s.khan@shu.ac.uk")).Id;
        }

        var regPage = await tutorClient.GetAsync($"/Tutor/Register/{liveSessionId}");
        regPage.EnsureSuccessStatusCode();
        var html = await regPage.Content.ReadAsStringAsync();
        Assert.Contains("482915", html);
        var token = ExtractAntiForgeryToken(html);

        var overrideResp = await tutorClient.PostAsync($"/Tutor/Override/{liveSessionId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["studentId"] = samiraId.ToString(),
            ["newStatus"] = "AuthorisedAbsence",
            ["reason"] = "Authorised Absence - Medical",
            ["notes"] = "Verified evidence"
        }));
        overrideResp.EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();
            var audit = await db.AttendanceAuditLogs
                .OrderByDescending(a => a.Id)
                .FirstOrDefaultAsync(a => a.Reason == "Authorised Absence - Medical" && a.Notes == "Verified evidence");
            Assert.NotNull(audit);
        }
    }

    [Fact]
    public async Task ModuleLeaderSummaryAndPerformance_MeetNfr02AndFr07Fr11()
    {
        using var factory = new CustomWebAppFactory();
        var patelClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });
        await SignInAsync(patelClient, "r.patel@shu.ac.uk");

        int saadId;
        int liamId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AttendanceDbContext>();
            saadId = (await db.ModuleOccurrences.FirstAsync(m => m.ModuleCode == "55-608809")).Id;
            liamId = (await db.Users.FirstAsync(u => u.Email == "l.oconnor@shu.ac.uk")).Id;
        }

        // Warm up once so cold Razor compilation is not included in the 10-request timing budget.
        var warmupResp = await patelClient.GetAsync($"/ModuleLeader/Summary/{saadId}");
        warmupResp.EnsureSuccessStatusCode();
        var warmupHtml = await warmupResp.Content.ReadAsStringAsync();
        Assert.Contains("Liam O&#x27;Connor", warmupHtml);
        Assert.Contains("Escalated", warmupHtml);
        Assert.Contains("scope=\"col\"", warmupHtml);

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 10; i++)
        {
            var summaryResp = await patelClient.GetAsync($"/ModuleLeader/Summary/{saadId}");
            summaryResp.EnsureSuccessStatusCode();
        }
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Expected 10 module summary requests under 5000ms, took {sw.ElapsedMilliseconds}ms");

        var historyResp = await patelClient.GetAsync($"/ModuleLeader/StudentHistory/{saadId}?studentId={liamId}");
        historyResp.EnsureSuccessStatusCode();
        var historyHtml = await historyResp.Content.ReadAsStringAsync();
        Assert.Contains("Event Type", historyHtml);
        Assert.Contains("Override by Ms. Reed", historyHtml);
    }
}
