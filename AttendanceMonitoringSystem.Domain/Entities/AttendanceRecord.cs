namespace AttendanceMonitoringSystem.Domain.Entities;

public class AttendanceRecord
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public int StudentId { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.NotRecorded;
    public DateTime? RecordedAtUtc { get; set; }
    public string? SourceNote { get; set; }

    public TeachingSession? Session { get; set; }
    public User? Student { get; set; }
    public ICollection<AttendanceAuditLog> AuditLogs { get; set; } = new List<AttendanceAuditLog>();

    public void MarkPresent(DateTime nowUtc)
    {
        Status = AttendanceStatus.Present;
        RecordedAtUtc = nowUtc;
        SourceNote = $"Checked in via PIN at {nowUtc:HH:mm}";
    }

    // Requires a non-blank reason and always appends an immutable audit log entry for every override.
    public AttendanceAuditLog Override(
        AttendanceStatus newStatus,
        int actorId,
        string reason,
        string? notes,
        DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required when overriding attendance.", nameof(reason));

        var previous = Status;
        Status = newStatus;
        RecordedAtUtc = nowUtc;
        SourceNote = string.IsNullOrWhiteSpace(notes)
            ? $"Override: {reason.Trim()}"
            : $"Override: {reason.Trim()} — {notes.Trim()}";

        var audit = new AttendanceAuditLog
        {
            AttendanceRecordId = Id,
            ActorUserId = actorId,
            PreviousStatus = previous,
            NewStatus = newStatus,
            Reason = reason.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            ChangedAtUtc = nowUtc
        };
        AuditLogs.Add(audit);
        return audit;
    }
}

public class AttendanceAuditLog
{
    public int Id { get; set; }
    public int AttendanceRecordId { get; set; }
    public int ActorUserId { get; set; }
    public AttendanceStatus PreviousStatus { get; set; }
    public AttendanceStatus NewStatus { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime ChangedAtUtc { get; set; }

    public AttendanceRecord? AttendanceRecord { get; set; }
    public User? ActorUser { get; set; }
}
