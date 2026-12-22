using System.Globalization;
using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Business.Services;

public sealed record ComplianceResult(
    int Attended,
    int Scheduled,
    double Percentage,
    bool IsCompliant,
    bool IsEscalated);

public static class ComplianceCalculator
{
    // Minimum attendance percentage required to be considered compliant.
    public const double ComplianceThresholdPercent = 75.0;

    public static ComplianceResult Evaluate(IEnumerable<(TeachingSession Session, AttendanceStatus Status)> pastSessions)
    {
        // Sort oldest-to-newest so the consecutive-weeks check can scan in chronological order.
        var ordered = pastSessions
            .OrderBy(x => x.Session.StartUtc)
            .ToList();

        int attended = 0;
        int scheduled = 0;

        foreach (var (_, status) in ordered)
        {
            // Skip authorised absences so they do not affect the total or lower the percentage.
            if (status == AttendanceStatus.AuthorisedAbsence)
                continue;

            scheduled++;
            if (status.CountsAsAttended())
                attended++;
        }

        // Default to 100% if no countable sessions have happened yet (avoids dividing by zero).
        double percentage = scheduled == 0 ? 100.0 : Math.Round((double)attended / scheduled * 100.0, 1);
        bool isCompliant = percentage >= ComplianceThresholdPercent;
        bool isEscalated = HasTwoConsecutiveWeeksAbsent(ordered);

        return new ComplianceResult(attended, scheduled, percentage, isCompliant, isEscalated);
    }

    // Returns true when a student has unexcused absences across 2 or more consecutive teaching weeks.
    public static bool HasTwoConsecutiveWeeksAbsent(IEnumerable<(TeachingSession Session, AttendanceStatus Status)> orderedPastSessions)
    {
        var weekStatuses = orderedPastSessions
            .GroupBy(x => ISOWeek.GetYear(x.Session.StartUtc) * 100 + ISOWeek.GetWeekOfYear(x.Session.StartUtc))
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                bool anyAttendedOrAuthorised = g.Any(x => x.Status.CountsAsAttended() || x.Status == AttendanceStatus.AuthorisedAbsence);
                bool anyUnexcusedAbsent = g.Any(x => x.Status == AttendanceStatus.Absent);
                return !anyAttendedOrAuthorised && anyUnexcusedAbsent;
            })
            .ToList();

        int streak = 0;
        foreach (bool absentWeek in weekStatuses)
        {
            if (absentWeek)
            {
                streak++;
                if (streak >= 2)
                    return true;
            }
            else
            {
                streak = 0;
            }
        }

        return false;
    }
}
