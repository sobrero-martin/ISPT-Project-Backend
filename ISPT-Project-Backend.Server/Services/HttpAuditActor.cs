using System.Security.Claims;
using BD;
using Microsoft.AspNetCore.Http;

namespace ISPT_Project_Backend.Server.Services;

public sealed class HttpAuditActor(IHttpContextAccessor httpContextAccessor) : IAuditActor
{
    public Guid GetActorId()
    {
        var user = httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
            return AuditActorDefaults.SystemActorId;

        var value = user.FindFirstValue("ID")
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("sub");

        if (!Guid.TryParse(value, out var actorId))
            throw new InvalidOperationException("El usuario autenticado no tiene un GUID válido para registrar su trazabilidad en el sistema.");

        return actorId;
    }
}
