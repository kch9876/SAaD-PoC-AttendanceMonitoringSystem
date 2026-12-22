using System.Security.Claims;
using AttendanceMonitoringSystem.Business.Ports;
using AttendanceMonitoringSystem.Domain.Security;
using Microsoft.AspNetCore.Authorization;

namespace AttendanceMonitoringSystem.Adapters.Web.Authorization;

// Requirement markers and resource wrappers passed into IAuthorizationService.AuthorizeAsync(...).
public sealed class TutorSessionRequirement : IAuthorizationRequirement;

public sealed class ModuleLeaderModuleRequirement : IAuthorizationRequirement;

public sealed record SessionResource(int SessionId);

public sealed record ModuleResource(int ModuleOccurrenceId);

// Enforces resource-level ownership (not just role membership). Fails by default unless context.Succeed() is called.
public class SessionAccessAuthorizationHandler : AuthorizationHandler<IAuthorizationRequirement, object>
{
    private readonly IAttendanceGateway _gateway;

    public SessionAccessAuthorizationHandler(IAttendanceGateway gateway)
    {
        _gateway = gateway;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        IAuthorizationRequirement requirement,
        object resource)
    {
        // Read the signed-in user's ID from the auth cookie; bail out (deny) if missing or invalid.
        var userIdClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdClaim, out int userId))
            return;

        if (requirement is TutorSessionRequirement && resource is SessionResource sessionRes) // Tutor check: role + assigned to this session.
        {
            if (context.User.IsInRole(AppRoles.Tutor) && await _gateway.IsUserAssignedTutorForSessionAsync(sessionRes.SessionId, userId))
            {
                context.Succeed(requirement);
            }
        }
        else if (requirement is ModuleLeaderModuleRequirement && resource is ModuleResource moduleRes) // Module Leader check: role + leads this module.
        {
            if (context.User.IsInRole(AppRoles.ModuleLeader) && await _gateway.IsUserModuleLeaderForModuleAsync(moduleRes.ModuleOccurrenceId, userId))
            {
                context.Succeed(requirement);
            }
        }
    }
}
