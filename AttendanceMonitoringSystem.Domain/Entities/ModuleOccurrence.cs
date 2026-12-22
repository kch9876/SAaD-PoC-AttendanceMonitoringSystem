namespace AttendanceMonitoringSystem.Domain.Entities;

public class ModuleOccurrence
{
    public int Id { get; set; }
    public string ModuleCode { get; set; } = string.Empty;
    public string ModuleTitle { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = "2026/27";
    public int ModuleLeaderId { get; set; }

    public User? ModuleLeader { get; set; }
    public ICollection<Enrolment> Enrolments { get; set; } = new List<Enrolment>();
    public ICollection<TeachingSession> TeachingSessions { get; set; } = new List<TeachingSession>();

    public string DisplayName => $"{ModuleCode} {ModuleTitle}";
}

public class Enrolment
{
    public int Id { get; set; }
    public int ModuleOccurrenceId { get; set; }
    public int StudentId { get; set; }

    public ModuleOccurrence? ModuleOccurrence { get; set; }
    public User? Student { get; set; }
}
