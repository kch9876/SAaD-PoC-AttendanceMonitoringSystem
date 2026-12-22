using AttendanceMonitoringSystem.Business.Services;
using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Tests;

public class ComplianceCalculatorTests
{
    [Fact]
    public void Evaluate_ExcludesAuthorisedAbsenceFromDenominator_AndChecks75PercentThreshold()
    {
        var baseDate = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc);
        var sessions = new List<(TeachingSession, AttendanceStatus)>
        {
            (new TeachingSession { StartUtc = baseDate }, AttendanceStatus.Present),
            (new TeachingSession { StartUtc = baseDate.AddDays(7) }, AttendanceStatus.AuthorisedAbsence),
            (new TeachingSession { StartUtc = baseDate.AddDays(14) }, AttendanceStatus.Present),
            (new TeachingSession { StartUtc = baseDate.AddDays(21) }, AttendanceStatus.Present)
        };

        var result = ComplianceCalculator.Evaluate(sessions);

        Assert.Equal(3, result.Attended);
        Assert.Equal(3, result.Scheduled);
        Assert.Equal(100.0, result.Percentage);
        Assert.True(result.IsCompliant);
        Assert.False(result.IsEscalated);
    }

    [Fact]
    public void Evaluate_TwoConsecutiveWeeksAbsent_FlagsEscalation()
    {
        var baseDate = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc);
        var sessions = new List<(TeachingSession, AttendanceStatus)>
        {
            (new TeachingSession { StartUtc = baseDate }, AttendanceStatus.Present),
            (new TeachingSession { StartUtc = baseDate.AddDays(7) }, AttendanceStatus.Absent),
            (new TeachingSession { StartUtc = baseDate.AddDays(14) }, AttendanceStatus.Absent)
        };

        var result = ComplianceCalculator.Evaluate(sessions);

        Assert.Equal(33.3, result.Percentage);
        Assert.False(result.IsCompliant);
        Assert.True(result.IsEscalated);
    }

    [Fact]
    public void Evaluate_AuthorisedAbsenceBreaksConsecutiveAbsenceStreak()
    {
        var baseDate = new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc);
        var sessions = new List<(TeachingSession, AttendanceStatus)>
        {
            (new TeachingSession { StartUtc = baseDate }, AttendanceStatus.Absent),
            (new TeachingSession { StartUtc = baseDate.AddDays(7) }, AttendanceStatus.AuthorisedAbsence),
            (new TeachingSession { StartUtc = baseDate.AddDays(14) }, AttendanceStatus.Absent)
        };

        var result = ComplianceCalculator.Evaluate(sessions);

        Assert.False(result.IsEscalated);
    }
}
