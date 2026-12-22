using AttendanceMonitoringSystem.Business.Models;
using AttendanceMonitoringSystem.Business.Ports;
using AttendanceMonitoringSystem.Business.Strategies;
using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Business.Services;

public class AttendanceService
{
    private readonly IAttendanceGateway _gateway;
    private readonly ICheckInStrategy _checkInStrategy;

    public AttendanceService(IAttendanceGateway gateway, ICheckInStrategy checkInStrategy)
    {
        _gateway = gateway;
        _checkInStrategy = checkInStrategy;
    }

    // ==== Student PIN Check-In ====

    // Step 1 of student check-in: validate the PIN, enrolment, window, and duplicate status to preview the class.
    public async Task<PinLookupResult> LookupSessionByPinAsync(int studentId, string pin, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(pin) || pin.Trim().Length != 6 || !pin.Trim().All(char.IsDigit)) // Format check: must be 6 digits.
            return PinLookupResult.Invalid("Please enter a 6-digit numeric session PIN.");

        var session = await _gateway.FindSessionByPinAsync(pin.Trim());
        if (session is null || !await _gateway.IsStudentEnrolledAsync(session.ModuleOccurrenceId, studentId)) // Missing session or not enrolled: generic error to avoid leaking timetable info.
        {
            return PinLookupResult.Invalid("Invalid or expired PIN. Please check the 6-digit code with your tutor and try again.");
        }

        var validation = _checkInStrategy.ValidateCheckIn(session, pin, nowUtc);
        var classTitle = $"{session.ModuleOccurrence?.DisplayName} ({session.SessionType})";
        var timeRange = $"{session.StartUtc:HH:mm}–{session.EndUtc:HH:mm}";
        var tutorName = session.Tutor?.Name ?? "Tutor";

        if (validation.IsWindowClosed) // Valid PIN, but the session has already ended.
            return PinLookupResult.Closed(validation.ErrorMessage, session.Id, classTitle, timeRange, session.Room, tutorName, session.EndUtc);

        if (!validation.IsValid) // Wrong PIN or session has not opened yet.
            return PinLookupResult.Invalid(validation.ErrorMessage);

        var existing = await _gateway.GetExistingRecordAsync(session.Id, studentId);
        if (existing is not null && existing.Status.CountsAsAttended()) // Prevent duplicate check-ins if already marked attended.
            return PinLookupResult.AlreadyCheckedIn(session.Id, classTitle, timeRange, session.Room, tutorName, session.EndUtc, existing.RecordedAtUtc);

        return PinLookupResult.Ready(session.Id, classTitle, timeRange, session.Room, tutorName, session.EndUtc);
    }

    // Step 2 of student check-in: re-validate the PIN and record Present if the student is not already marked.
    public async Task<CheckInOutcome> CheckInAsync(int studentId, string pin, DateTime nowUtc)
    {
        var session = await _gateway.FindSessionByPinAsync(pin.Trim());
        if (session is null || !await _gateway.IsStudentEnrolledAsync(session.ModuleOccurrenceId, studentId)) // Re-check session exists and student is enrolled.
            return CheckInOutcome.Invalid("Invalid or expired PIN. Please check the 6-digit code with your tutor and try again.");

        var validation = _checkInStrategy.ValidateCheckIn(session, pin, nowUtc);
        var classTitle = $"{session.ModuleOccurrence?.DisplayName} ({session.SessionType})";

        if (!validation.IsValid) // Re-check PIN and time window (never trust the preview step alone).
            return CheckInOutcome.Failed(validation.IsWindowClosed, validation.ErrorMessage, classTitle, session.StartUtc, session.EndUtc, session.Room);

        var record = await _gateway.GetOrCreateRecordAsync(session.Id, studentId);
        if (!record.Status.CountsAsAttended()) // Only save if not already attended so the original timestamp is preserved.
        {
            record.MarkPresent(nowUtc);
            await _gateway.SaveCheckInAsync(record);
        }

        return CheckInOutcome.Success(classTitle, session.StartUtc, session.EndUtc, session.Room, record.RecordedAtUtc);
    }

    // ==== Tutor Override ====

    // Manually change a student's attendance status and save the required audit log entry.
    public async Task<AttendanceAuditLog> OverrideAsync(
        int sessionId,
        int studentId,
        AttendanceStatus newStatus,
        int actorId,
        string reason,
        string? notes,
        DateTime nowUtc)
    {
        var record = await _gateway.GetOrCreateRecordAsync(sessionId, studentId);
        var auditLog = record.Override(newStatus, actorId, reason, notes, nowUtc);
        await _gateway.SaveOverrideAsync(record, auditLog);
        return auditLog;
    }

    // ==== Student Read Views ====

    // Build the student's overall and per-module compliance summary for the My Attendance page.
    public async Task<StudentSummaryDto> GetStudentSummaryAsync(int studentId, DateTime nowUtc)
    {
        var user = await _gateway.GetUserByIdAsync(studentId);
        var data = await _gateway.GetStudentEnrolledModulesWithSessionsAsync(studentId, nowUtc);

        var modules = new List<StudentModuleComplianceDto>();
        int totalAttended = 0;
        int totalScheduled = 0;

        foreach (var (module, sessions) in data)
        {
            var past = sessions
                .Where(s => s.Session.StartUtc <= nowUtc)
                .Select(s => (s.Session, ResolveEffectiveStatus(s.Session, s.Record, nowUtc)))
                .ToList();

            var result = ComplianceCalculator.Evaluate(past);
            totalAttended += result.Attended;
            totalScheduled += result.Scheduled;

            modules.Add(new StudentModuleComplianceDto(
                module.Id,
                module.ModuleCode,
                module.ModuleTitle,
                result.Attended,
                result.Scheduled,
                result.Percentage,
                result.IsCompliant,
                result.IsEscalated));
        }

        double overallPct = totalScheduled == 0 ? 100.0 : Math.Round((double)totalAttended / totalScheduled * 100.0, 1);
        int compliantCount = modules.Count(m => m.IsCompliant);

        return new StudentSummaryDto(
            user?.Name ?? "Student",
            overallPct,
            totalAttended,
            totalScheduled,
            compliantCount,
            modules.Count,
            modules);
    }

    // Collect the student's recorded or missed sessions from the last N days, newest first.
    public async Task<IReadOnlyList<StudentActivityItemDto>> GetStudentRecentActivityAsync(int studentId, DateTime nowUtc, int days = 14)
    {
        var data = await _gateway.GetStudentEnrolledModulesWithSessionsAsync(studentId, nowUtc);
        var cutoff = nowUtc.AddDays(-days);

        var items = new List<StudentActivityItemDto>();
        foreach (var (module, sessions) in data)
        {
            foreach (var (session, record) in sessions)
            {
                if (session.StartUtc < cutoff || session.StartUtc > nowUtc)
                    continue;
                var status = ResolveEffectiveStatus(session, record, nowUtc);
                if (status == AttendanceStatus.NotRecorded)
                    continue;

                var details = record?.SourceNote
                    ?? (status == AttendanceStatus.Absent
                        ? "No check-in recorded"
                        : $"Recorded at {(record?.RecordedAtUtc ?? session.StartUtc):HH:mm}");
                items.Add(new StudentActivityItemDto(
                    $"{module.DisplayName} ({session.SessionType})",
                    session.StartUtc.Date,
                    session.StartUtc,
                    session.EndUtc,
                    status,
                    details));
            }
        }

        return items.OrderByDescending(i => i.StartUtc).ToList();
    }

    // ==== Tutor Session Views ====

    // Split a tutor's assigned sessions into today's schedule (earliest first) and past sessions (newest first).
    public async Task<(IReadOnlyList<TutorSessionSummaryDto> Today, IReadOnlyList<TutorSessionSummaryDto> Historical)>
        GetTutorSessionsAsync(int tutorId, DateTime nowUtc)
    {
        var sessions = await _gateway.GetTutorSessionsAsync(tutorId);
        var todayDate = nowUtc.Date;

        var today = new List<TutorSessionSummaryDto>();
        var historical = new List<TutorSessionSummaryDto>();

        foreach (var s in sessions.OrderBy(x => x.StartUtc))
        {
            int enrolled = s.ModuleOccurrence?.Enrolments.Count ?? 0;
            int registered = s.AttendanceRecords.Count(r => r.Status.CountsAsAttended());
            var dto = new TutorSessionSummaryDto(
                s.Id,
                $"{s.ModuleOccurrence?.DisplayName} ({s.SessionType})",
                s.StartUtc,
                s.EndUtc,
                s.Room,
                s.IsWindowOpen(nowUtc),
                registered,
                enrolled);

            if (s.StartUtc.Date == todayDate)
                today.Add(dto);
            else if (s.StartUtc.Date < todayDate)
                historical.Add(dto);
        }

        return (today, historical.OrderByDescending(x => x.StartUtc).ToList());
    }

    // Load the class register (PIN, window state, and enrolled students) for one teaching session.
    public Task<TutorSessionRegisterDto?> GetSessionRegisterAsync(int sessionId) =>
        _gateway.GetSessionRegisterAsync(sessionId);

    // ==== Module Leader Views ====

    // List every module led by this user with its mean attendance, cohort size, and escalation count.
    public async Task<IReadOnlyList<ModuleLeaderModuleDto>> GetModuleLeaderModulesAsync(int moduleLeaderId, DateTime nowUtc)
    {
        var modules = await _gateway.GetLedModulesAsync(moduleLeaderId);
        var result = new List<ModuleLeaderModuleDto>();

        foreach (var m in modules)
        {
            var summary = await GetModuleSummaryAsync(m.Id, nowUtc);
            if (summary is null) continue;
            result.Add(new ModuleLeaderModuleDto(
                summary.ModuleOccurrenceId,
                summary.ModuleCode,
                summary.ModuleTitle,
                m.AcademicYear,
                summary.MeanAttendancePercentage,
                summary.EnrolledCount,
                summary.EscalatedCount));
        }

        return result;
    }

    // Compute compliance and escalation status for every enrolled student in one module.
    public async Task<ModuleSummaryDto?> GetModuleSummaryAsync(int moduleOccurrenceId, DateTime nowUtc)
    {
        var module = await _gateway.GetModuleWithDetailsAsync(moduleOccurrenceId);
        if (module is null) return null;

        var pastSessions = module.TeachingSessions
            .Where(s => s.StartUtc <= nowUtc)
            .OrderBy(s => s.StartUtc)
            .ToList();

        var studentRows = new List<ModuleStudentRowDto>();
        foreach (var enrolment in module.Enrolments.OrderBy(e => e.Student?.Name))
        {
            var student = enrolment.Student;
            if (student is null) continue;

            var sessionStatuses = pastSessions.Select(s =>
            {
                var rec = s.AttendanceRecords.FirstOrDefault(r => r.StudentId == student.Id);
                return (s, ResolveEffectiveStatus(s, rec, nowUtc));
            });

            var result = ComplianceCalculator.Evaluate(sessionStatuses);
            studentRows.Add(new ModuleStudentRowDto(
                student.Id,
                student.Name,
                student.StudentOrStaffNumber,
                result.Attended,
                result.Scheduled,
                result.Percentage,
                result.IsCompliant,
                result.IsEscalated));
        }

        double meanPct = studentRows.Count == 0
            ? 100.0
            : Math.Round(studentRows.Average(r => r.AttendancePercentage), 1);

        int escalated = studentRows.Count(r => r.IsEscalated);
        int compliant = studentRows.Count(r => r.IsCompliant);
        int nonCompliant = studentRows.Count(r => !r.IsCompliant && !r.IsEscalated);

        return new ModuleSummaryDto(
            module.Id,
            module.ModuleCode,
            module.ModuleTitle,
            meanPct,
            studentRows.Count,
            compliant,
            nonCompliant,
            escalated,
            studentRows);
    }

    // Build the session-by-session attendance breakdown for one student in one module.
    public async Task<StudentModuleHistoryDto?> GetStudentModuleHistoryAsync(int moduleOccurrenceId, int studentId, DateTime nowUtc)
    {
        var module = await _gateway.GetModuleWithDetailsAsync(moduleOccurrenceId);
        var student = await _gateway.GetUserByIdAsync(studentId);
        if (module is null || student is null) return null;

        var pastSessions = module.TeachingSessions
            .Where(s => s.StartUtc <= nowUtc)
            .OrderByDescending(s => s.StartUtc)
            .ToList();

        var evalInput = pastSessions
            .OrderBy(s => s.StartUtc)
            .Select(s =>
            {
                var rec = s.AttendanceRecords.FirstOrDefault(r => r.StudentId == studentId);
                return (s, ResolveEffectiveStatus(s, rec, nowUtc));
            })
            .ToList();

        var result = ComplianceCalculator.Evaluate(evalInput);

        int presentCount = 0;
        int authorisedCount = 0;
        int absentCount = 0;
        var rows = new List<StudentModuleHistoryRowDto>();

        foreach (var s in pastSessions)
        {
            var rec = s.AttendanceRecords.FirstOrDefault(r => r.StudentId == studentId);
            var status = ResolveEffectiveStatus(s, rec, nowUtc);
            if (status.CountsAsAttended()) presentCount++;
            else if (status == AttendanceStatus.AuthorisedAbsence) authorisedCount++;
            else if (status == AttendanceStatus.Absent) absentCount++;

            var details = rec?.SourceNote ?? (status == AttendanceStatus.Absent ? "No check-in recorded" : "Pending");
            rows.Add(new StudentModuleHistoryRowDto(s.StartUtc, s.EndUtc, s.SessionType, status, details));
        }

        return new StudentModuleHistoryDto(
            module.Id,
            module.ModuleCode,
            module.ModuleTitle,
            student.Id,
            student.Name,
            student.StudentOrStaffNumber,
            result.Attended,
            result.Scheduled,
            result.Percentage,
            result.IsCompliant,
            result.IsEscalated,
            presentCount,
            authorisedCount,
            absentCount,
            rows);
    }

    // ==== Demo & Shared Helpers ====

    // Clear today's live demo check-ins for a student (used only by the development PoC dock).
    public Task ResetStudentLiveCheckInsAsync(int studentId, DateTime nowUtc) =>
        _gateway.ResetStudentLiveDemoCheckInsAsync(studentId, nowUtc);

    // Treat closed sessions with no saved record as Absent so they count toward percentages and escalation.
    private static AttendanceStatus ResolveEffectiveStatus(TeachingSession session, AttendanceRecord? record, DateTime nowUtc) =>
        record is not null
            ? record.Status
            : (session.EndUtc < nowUtc ? AttendanceStatus.Absent : AttendanceStatus.NotRecorded);
}
