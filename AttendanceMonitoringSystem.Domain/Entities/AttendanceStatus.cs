namespace AttendanceMonitoringSystem.Domain.Entities;

public enum AttendanceStatus
{
    NotRecorded = 0,
    Present = 1,
    Absent = 2,
    LateArrival = 3,
    LeftEarly = 4,
    AuthorisedAbsence = 5
}

public static class AttendanceStatusExtensions
{
    public static string ToDisplayLabel(this AttendanceStatus status) => status switch
    {
        AttendanceStatus.NotRecorded => "Not Recorded",
        AttendanceStatus.Present => "Present",
        AttendanceStatus.Absent => "Absent",
        AttendanceStatus.LateArrival => "Late Arrival",
        AttendanceStatus.LeftEarly => "Left Early",
        AttendanceStatus.AuthorisedAbsence => "Authorised Absence",
        _ => status.ToString()
    };

    public static bool CountsAsAttended(this AttendanceStatus status) =>
        status is AttendanceStatus.Present or AttendanceStatus.LateArrival or AttendanceStatus.LeftEarly;

    public static bool CountsTowardDenominator(this AttendanceStatus status) =>
        status is not AttendanceStatus.AuthorisedAbsence and not AttendanceStatus.NotRecorded;
}
