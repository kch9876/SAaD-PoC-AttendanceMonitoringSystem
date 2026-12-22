using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Business.Strategies;

public sealed class PinCheckInStrategy : ICheckInStrategy
{
    public CheckInValidationResult ValidateCheckIn(TeachingSession session, string credential, DateTime nowUtc)
    {
        // Reject wrong or mismatched PINs with a generic error.
        if (!session.VerifyPin(credential))
        {
            return CheckInValidationResult.Invalid(
                "Invalid or expired PIN. Please check the 6-digit code with your tutor and try again.");
        }

        // Tell the student when a valid PIN belongs to a session that has already ended.
        if (session.HasWindowClosed(nowUtc))
        {
            return CheckInValidationResult.ClosedWindow(
                $"The check-in window ended at {session.EndUtc:HH:mm}. Please ask your tutor to record your attendance manually.");
        }

        // Return the same generic message for unopened/upcoming sessions so timetable details are not leaked.
        if (!session.IsWindowOpen(nowUtc))
        {
            return CheckInValidationResult.Invalid(
                "Invalid or expired PIN. Please check the 6-digit code with your tutor and try again.");
        }

        return CheckInValidationResult.Success();
    }
}
