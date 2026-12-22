using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Business.Models;

public sealed record PinLookupResult(
    bool Found,
    bool CanRegister,
    bool WindowClosed,
    bool AlreadyRegistered,
    string? ErrorMessage,
    int? SessionId,
    string? ClassTitle,
    string? TimeRange,
    string? Room,
    string? TutorName,
    DateTime? EndUtc,
    DateTime? RecordedAtUtc)
{
    public static PinLookupResult Invalid(string? errorMessage) =>
        new(false, false, false, false, errorMessage, null, null, null, null, null, null, null);

    public static PinLookupResult Closed(string? errorMessage, int sessionId, string classTitle, string timeRange, string room, string tutorName, DateTime endUtc) =>
        new(true, false, true, false, errorMessage, sessionId, classTitle, timeRange, room, tutorName, endUtc, null);

    public static PinLookupResult AlreadyCheckedIn(int sessionId, string classTitle, string timeRange, string room, string tutorName, DateTime endUtc, DateTime? recordedAtUtc) =>
        new(true, false, false, true, null, sessionId, classTitle, timeRange, room, tutorName, endUtc, recordedAtUtc);

    public static PinLookupResult Ready(int sessionId, string classTitle, string timeRange, string room, string tutorName, DateTime endUtc) =>
        new(true, true, false, false, null, sessionId, classTitle, timeRange, room, tutorName, endUtc, null);
}

public sealed record CheckInOutcome(
    bool Succeeded,
    bool WindowClosed,
    string? ErrorMessage,
    string? ClassTitle,
    DateTime? StartUtc,
    DateTime? EndUtc,
    string? Room,
    DateTime? RecordedAtUtc)
{
    public static CheckInOutcome Invalid(string? errorMessage) =>
        new(false, false, errorMessage, null, null, null, null, null);

    public static CheckInOutcome Failed(bool windowClosed, string? errorMessage, string classTitle, DateTime startUtc, DateTime endUtc, string room) =>
        new(false, windowClosed, errorMessage, classTitle, startUtc, endUtc, room, null);

    public static CheckInOutcome Success(string classTitle, DateTime startUtc, DateTime endUtc, string room, DateTime? recordedAtUtc) =>
        new(true, false, null, classTitle, startUtc, endUtc, room, recordedAtUtc);
}

public sealed record StudentModuleComplianceDto(
    int ModuleOccurrenceId,
    string ModuleCode,
    string ModuleTitle,
    int AttendedCount,
    int CountedScheduledCount,
    double AttendancePercentage,
    bool IsCompliant,
    bool IsEscalated);

public sealed record StudentSummaryDto(
    string StudentName,
    double OverallPercentage,
    int TotalAttended,
    int TotalScheduled,
    int CompliantModules,
    int TotalModules,
    IReadOnlyList<StudentModuleComplianceDto> Modules);

public sealed record StudentActivityItemDto(
    string ClassTitle,
    DateTime SessionDateUtc,
    DateTime StartUtc,
    DateTime EndUtc,
    AttendanceStatus Status,
    string Details);

public sealed record TutorSessionSummaryDto(
    int SessionId,
    string ClassTitle,
    DateTime StartUtc,
    DateTime EndUtc,
    string Room,
    bool IsLive,
    int RegisteredCount,
    int EnrolledCount);

public sealed record SessionRegisterRowDto(
    int StudentId,
    string StudentName,
    string StudentNumber,
    AttendanceStatus CurrentStatus,
    string? LastDetails);

public sealed record TutorSessionRegisterDto(
    int SessionId,
    string ClassTitle,
    string Room,
    DateTime StartUtc,
    DateTime EndUtc,
    bool IsWindowOpen,
    string CheckInPin,
    IReadOnlyList<SessionRegisterRowDto> Rows);

public sealed record ModuleLeaderModuleDto(
    int ModuleOccurrenceId,
    string ModuleCode,
    string ModuleTitle,
    string AcademicYear,
    double MeanAttendancePercentage,
    int EnrolledCount,
    int EscalatedCount);

public sealed record ModuleStudentRowDto(
    int StudentId,
    string StudentName,
    string StudentNumber,
    int AttendedCount,
    int ScheduledCount,
    double AttendancePercentage,
    bool IsCompliant,
    bool IsEscalated);

public sealed record ModuleSummaryDto(
    int ModuleOccurrenceId,
    string ModuleCode,
    string ModuleTitle,
    double MeanAttendancePercentage,
    int EnrolledCount,
    int CompliantCount,
    int NonCompliantCount,
    int EscalatedCount,
    IReadOnlyList<ModuleStudentRowDto> Students);

public sealed record StudentModuleHistoryRowDto(
    DateTime StartUtc,
    DateTime EndUtc,
    string EventType,
    AttendanceStatus Status,
    string Details);

public sealed record StudentModuleHistoryDto(
    int ModuleOccurrenceId,
    string ModuleCode,
    string ModuleTitle,
    int StudentId,
    string StudentName,
    string StudentNumber,
    int AttendedCount,
    int ScheduledCount,
    double AttendancePercentage,
    bool IsCompliant,
    bool IsEscalated,
    int PresentCount,
    int AuthorisedCount,
    int AbsentCount,
    IReadOnlyList<StudentModuleHistoryRowDto> Sessions);
