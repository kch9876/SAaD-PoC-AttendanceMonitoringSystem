using AttendanceMonitoringSystem.Business.Models;
using AttendanceMonitoringSystem.Domain.Entities;

namespace AttendanceMonitoringSystem.Business.Ports;

public interface IAttendanceGateway
{
    Task<User?> GetUserByEmailAsync(string email);
    Task<User?> GetUserByIdAsync(int userId);
    Task<TeachingSession?> GetSessionAsync(int sessionId);
    Task<TeachingSession?> FindSessionByPinAsync(string pin);
    Task<bool> IsStudentEnrolledAsync(int moduleOccurrenceId, int studentId);
    Task<AttendanceRecord?> GetExistingRecordAsync(int sessionId, int studentId);
    Task<AttendanceRecord> GetOrCreateRecordAsync(int sessionId, int studentId);
    Task SaveCheckInAsync(AttendanceRecord record);
    Task SaveOverrideAsync(AttendanceRecord record, AttendanceAuditLog auditLog);

    Task<IReadOnlyList<(ModuleOccurrence Module, IReadOnlyList<(TeachingSession Session, AttendanceRecord? Record)> Sessions)>>
        GetStudentEnrolledModulesWithSessionsAsync(int studentId, DateTime nowUtc);

    Task<IReadOnlyList<TeachingSession>> GetTutorSessionsAsync(int tutorId);
    Task<TutorSessionRegisterDto?> GetSessionRegisterAsync(int sessionId);

    Task<IReadOnlyList<ModuleOccurrence>> GetLedModulesAsync(int moduleLeaderId);
    Task<ModuleOccurrence?> GetModuleWithDetailsAsync(int moduleOccurrenceId);

    Task<bool> IsUserAssignedTutorForSessionAsync(int sessionId, int userId);
    Task<bool> IsUserModuleLeaderForModuleAsync(int moduleOccurrenceId, int userId);
    Task ResetStudentLiveDemoCheckInsAsync(int studentId, DateTime nowUtc);
}
