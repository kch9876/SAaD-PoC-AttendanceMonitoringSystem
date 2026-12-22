using System.Security.Cryptography;
using AttendanceMonitoringSystem.Business.Models;
using AttendanceMonitoringSystem.Business.Ports;
using AttendanceMonitoringSystem.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AttendanceMonitoringSystem.Adapters.Persistence;

public class EfAttendanceGateway : IAttendanceGateway
{
    private readonly AttendanceDbContext _db;
    private readonly IMemoryCache _cache;

    public EfAttendanceGateway(AttendanceDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    // ==== Simple Lookups & PIN Cache ====

    // Look up a user (including their roles) by email address, case-insensitively.
    public Task<User?> GetUserByEmailAsync(string email) =>
        _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());

    // Look up a user (including their roles) by primary key ID.
    public Task<User?> GetUserByIdAsync(int userId) =>
        _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == userId);

    // Load a single teaching session with its module and assigned tutor.
    public Task<TeachingSession?> GetSessionAsync(int sessionId) =>
        _db.TeachingSessions
            .Include(s => s.ModuleOccurrence)
            .Include(s => s.Tutor)
            .FirstOrDefaultAsync(s => s.Id == sessionId);

    // Find a session by its 6-digit PIN, caching the PIN -> sessionId mapping in memory for 2 minutes.
    public async Task<TeachingSession?> FindSessionByPinAsync(string pin)
    {
        var trimmed = pin.Trim();
        var cacheKey = $"pin-session:{trimmed}";
        if (_cache.TryGetValue(cacheKey, out int cachedSessionId))
        {
            return await GetSessionAsync(cachedSessionId);
        }

        var session = await _db.TeachingSessions
            .Include(s => s.ModuleOccurrence)
            .Include(s => s.Tutor)
            .FirstOrDefaultAsync(s => s.CheckInPin == trimmed);

        if (session is not null)
        {
            _cache.Set(cacheKey, session.Id, TimeSpan.FromMinutes(2));
        }

        return session;
    }

    // Return true if the student is enrolled in the given module occurrence.
    public Task<bool> IsStudentEnrolledAsync(int moduleOccurrenceId, int studentId) =>
        _db.Enrolments.AnyAsync(e =>
            e.ModuleOccurrenceId == moduleOccurrenceId && e.StudentId == studentId);

    // Return the student's existing attendance record for a session, or null if none exists yet.
    public Task<AttendanceRecord?> GetExistingRecordAsync(int sessionId, int studentId) =>
        _db.AttendanceRecords
            .FirstOrDefaultAsync(r => r.SessionId == sessionId && r.StudentId == studentId);

    // ==== Creating & Saving Records ====

    // Fetch an existing attendance record (with audit logs), or insert a blank NotRecorded row first.
    public async Task<AttendanceRecord> GetOrCreateRecordAsync(int sessionId, int studentId)
    {
        var existing = await _db.AttendanceRecords
            .Include(r => r.AuditLogs)
            .FirstOrDefaultAsync(r => r.SessionId == sessionId && r.StudentId == studentId);

        if (existing is not null)
            return existing;

        var created = new AttendanceRecord
        {
            SessionId = sessionId,
            StudentId = studentId,
            Status = AttendanceStatus.NotRecorded
        };
        _db.AttendanceRecords.Add(created);
        await _db.SaveChangesAsync();
        return created;
    }

    // Persist changes to a student's attendance record (re-attaching it if EF Core is not tracking it).
    public Task SaveCheckInAsync(AttendanceRecord record)
    {
        if (_db.Entry(record).State == EntityState.Detached)
            _db.AttendanceRecords.Update(record);

        return _db.SaveChangesAsync();
    }

    // Save an attendance override and its new audit log entry in one atomic transaction.
    public Task SaveOverrideAsync(AttendanceRecord record, AttendanceAuditLog auditLog)
    {
        if (_db.Entry(record).State == EntityState.Detached)
            _db.AttendanceRecords.Update(record);

        if (auditLog.Id == 0 && _db.Entry(auditLog).State == EntityState.Detached)
            _db.AttendanceAuditLogs.Add(auditLog);

        // Atomic single-transaction persistence of status update + immutable audit log
        return _db.SaveChangesAsync();
    }

    // ==== Role-Specific Data Loaders ====

    // Load all modules a student is enrolled in, with each session and only that student's own record.
    public async Task<IReadOnlyList<(ModuleOccurrence Module, IReadOnlyList<(TeachingSession Session, AttendanceRecord? Record)> Sessions)>>
        GetStudentEnrolledModulesWithSessionsAsync(int studentId, DateTime nowUtc)
    {
        var moduleIds = await _db.Enrolments
            .Where(e => e.StudentId == studentId)
            .Select(e => e.ModuleOccurrenceId)
            .ToListAsync();

        var modules = await _db.ModuleOccurrences
            .Where(m => moduleIds.Contains(m.Id))
            .Include(m => m.TeachingSessions)
                .ThenInclude(s => s.AttendanceRecords.Where(r => r.StudentId == studentId))
            .OrderBy(m => m.ModuleCode)
            .ToListAsync();

        return modules
            .Select(m => (
                m,
                (IReadOnlyList<(TeachingSession, AttendanceRecord?)>)m.TeachingSessions
                    .OrderBy(s => s.StartUtc)
                    .Select(s => (s, s.AttendanceRecords.FirstOrDefault()))
                    .ToList()))
            .ToList();
    }

    // Load all sessions assigned to a tutor, including enrolments and attendance records.
    public async Task<IReadOnlyList<TeachingSession>> GetTutorSessionsAsync(int tutorId) =>
        await _db.TeachingSessions
            .Where(s => s.TutorId == tutorId)
            .Include(s => s.ModuleOccurrence!)
                .ThenInclude(m => m.Enrolments)
            .Include(s => s.AttendanceRecords)
            .OrderBy(s => s.StartUtc)
            .ToListAsync();

    // Load a session register, lazily generating a unique 6-digit PIN if empty, and build register rows.
    public async Task<TutorSessionRegisterDto?> GetSessionRegisterAsync(int sessionId)
    {
        var session = await _db.TeachingSessions
            .Include(s => s.ModuleOccurrence!)
                .ThenInclude(m => m.Enrolments)
                    .ThenInclude(e => e.Student)
            .Include(s => s.AttendanceRecords)
            .FirstOrDefaultAsync(s => s.Id == sessionId);

        if (session is null || session.ModuleOccurrence is null)
            return null;

        if (string.IsNullOrWhiteSpace(session.CheckInPin))
        {
            string pin;
            do
            {
                pin = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            } while (await _db.TeachingSessions.AnyAsync(s => s.CheckInPin == pin && s.Id != session.Id));

            session.CheckInPin = pin;
            await _db.SaveChangesAsync();
        }

        var nowUtc = DateTime.UtcNow;
        var rows = session.ModuleOccurrence.Enrolments
            .Where(e => e.Student is not null)
            .OrderBy(e => e.Student!.Name)
            .Select(e =>
            {
                var rec = session.AttendanceRecords.FirstOrDefault(r => r.StudentId == e.StudentId);
                var status = rec?.Status ?? (session.EndUtc < nowUtc ? AttendanceStatus.Absent : AttendanceStatus.NotRecorded);
                var details = rec?.SourceNote ?? (status == AttendanceStatus.Absent ? "No check-in recorded" : null);
                return new SessionRegisterRowDto(
                    e.StudentId,
                    e.Student!.Name,
                    e.Student.StudentOrStaffNumber,
                    status,
                    details);
            })
            .ToList();

        return new TutorSessionRegisterDto(
            session.Id,
            $"{session.ModuleOccurrence.DisplayName} ({session.SessionType})",
            session.Room,
            session.StartUtc,
            session.EndUtc,
            session.IsWindowOpen(nowUtc),
            session.CheckInPin,
            rows);
    }

    // Load all modules led by the given module leader, ordered by module code.
    public async Task<IReadOnlyList<ModuleOccurrence>> GetLedModulesAsync(int moduleLeaderId) =>
        await _db.ModuleOccurrences
            .Where(m => m.ModuleLeaderId == moduleLeaderId)
            .OrderBy(m => m.ModuleCode)
            .ToListAsync();

    // Load one module with all enrolled students, teaching sessions, and attendance records.
    public Task<ModuleOccurrence?> GetModuleWithDetailsAsync(int moduleOccurrenceId) =>
        _db.ModuleOccurrences
            .AsNoTracking()
            .AsSplitQuery()
            .Include(m => m.Enrolments)
                .ThenInclude(e => e.Student)
            .Include(m => m.TeachingSessions)
                .ThenInclude(s => s.AttendanceRecords)
            .FirstOrDefaultAsync(m => m.Id == moduleOccurrenceId);

    // ==== Authorisation Ownership Checks ====

    // Return true if the user is the assigned tutor for the given session.
    public Task<bool> IsUserAssignedTutorForSessionAsync(int sessionId, int userId) =>
        _db.TeachingSessions.AnyAsync(s => s.Id == sessionId && s.TutorId == userId);

    // Return true if the user is the module leader for the given module occurrence.
    public Task<bool> IsUserModuleLeaderForModuleAsync(int moduleOccurrenceId, int userId) =>
        _db.ModuleOccurrences.AnyAsync(m => m.Id == moduleOccurrenceId && m.ModuleLeaderId == userId);

    // ==== Demo Helper ====

    // Delete the student's attendance records for any currently live session (used by the dev PoC dock).
    public async Task ResetStudentLiveDemoCheckInsAsync(int studentId, DateTime nowUtc)
    {
        var liveRecords = await _db.AttendanceRecords
            .Where(r => r.StudentId == studentId
                        && r.Session != null
                        && r.Session.StartUtc <= nowUtc
                        && r.Session.EndUtc >= nowUtc)
            .ToListAsync();

        if (liveRecords.Count > 0)
        {
            _db.AttendanceRecords.RemoveRange(liveRecords);
            await _db.SaveChangesAsync();
        }
    }
}
