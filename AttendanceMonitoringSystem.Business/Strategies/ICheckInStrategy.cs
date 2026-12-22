using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Business.Strategies;

public sealed record CheckInValidationResult(
    bool IsValid,
    bool IsWindowClosed,
    string? ErrorMessage)
{
    public static CheckInValidationResult Success() => new(true, false, null);
    public static CheckInValidationResult ClosedWindow(string message) => new(false, true, message);
    public static CheckInValidationResult Invalid(string message) => new(false, false, message);
}

public interface ICheckInStrategy
{
    CheckInValidationResult ValidateCheckIn(TeachingSession session, string credential, DateTime nowUtc);
}
