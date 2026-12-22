using AttendanceMonitoringSystem.Business.Strategies;
using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Tests;

public class PinCheckInStrategyTests
{
    private readonly PinCheckInStrategy _strategy = new();

    [Fact]
    public void ValidateCheckIn_ValidPinWithinWindow_ReturnsSuccess()
    {
        var now = new DateTime(2026, 12, 16, 9, 15, 0, DateTimeKind.Utc);
        var session = new TeachingSession
        {
            CheckInPin = "482915",
            StartUtc = now.AddMinutes(-15),
            EndUtc = now.AddMinutes(45)
        };

        var result = _strategy.ValidateCheckIn(session, "482915", now);

        Assert.True(result.IsValid);
        Assert.False(result.IsWindowClosed);
    }

    [Fact]
    public void ValidateCheckIn_InvalidPin_ReturnsInvalidWithoutWindowClosed()
    {
        var now = new DateTime(2026, 12, 16, 9, 15, 0, DateTimeKind.Utc);
        var session = new TeachingSession
        {
            CheckInPin = "482915",
            StartUtc = now.AddMinutes(-15),
            EndUtc = now.AddMinutes(45)
        };

        var result = _strategy.ValidateCheckIn(session, "999999", now);

        Assert.False(result.IsValid);
        Assert.False(result.IsWindowClosed);
    }

    [Fact]
    public void ValidateCheckIn_ValidPinAfterWindowEnd_ReturnsClosedWindow()
    {
        var now = new DateTime(2026, 12, 16, 11, 0, 0, DateTimeKind.Utc);
        var session = new TeachingSession
        {
            CheckInPin = "482915",
            StartUtc = now.AddHours(-2),
            EndUtc = now.AddHours(-1)
        };

        var result = _strategy.ValidateCheckIn(session, "482915", now);

        Assert.False(result.IsValid);
        Assert.True(result.IsWindowClosed);
    }
}
