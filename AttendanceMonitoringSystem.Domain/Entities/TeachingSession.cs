namespace AttendanceMonitoringSystem.Domain.Entities;

public class TeachingSession
{
    public int Id { get; set; }
    public int ModuleOccurrenceId { get; set; }
    public int TutorId { get; set; }
    public string SessionType { get; set; } = "Lab"; // "Lab" or "Lec"
    public string Room { get; set; } = string.Empty;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public string CheckInPin { get; set; } = string.Empty;

    public ModuleOccurrence? ModuleOccurrence { get; set; }
    public User? Tutor { get; set; }
    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();

    public bool IsWindowOpen(DateTime nowUtc) => nowUtc >= StartUtc && nowUtc <= EndUtc;

    public bool HasWindowClosed(DateTime nowUtc) => nowUtc > EndUtc;

    public bool VerifyPin(string pin) =>
        !string.IsNullOrWhiteSpace(pin) &&
        string.Equals(CheckInPin, pin.Trim(), StringComparison.Ordinal);
}
