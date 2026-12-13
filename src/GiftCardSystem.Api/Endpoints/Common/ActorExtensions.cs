using System.Security.Claims;

namespace GiftCardSystem.Api.Endpoints.Common;

internal static class ActorExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
