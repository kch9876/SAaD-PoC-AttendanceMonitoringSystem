using AttendanceMonitoringSystem.Business.Models;

namespace AttendanceMonitoringSystem.Adapters.Web.Models;

public class CheckInViewModel
{
    public string FirstName { get; set; } = "Student";
    public string Pin { get; set; } = string.Empty;
    public PinLookupResult? Lookup { get; set; }
}
