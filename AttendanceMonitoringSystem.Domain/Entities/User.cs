namespace AttendanceMonitoringSystem.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string StudentOrStaffNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    public ICollection<UserRole> Roles { get; set; } = new List<UserRole>();

    public bool HasRole(string roleName) =>
        Roles.Any(r => string.Equals(r.RoleName, roleName, StringComparison.OrdinalIgnoreCase));
}

public class UserRole
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public User? User { get; set; }
}
