using System.Security.Claims;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Accounts;

internal static class AccountEndpointMappings
{
    public static SetNotificationEmailCommand ToCommand(this EmailRequest request, ClaimsPrincipal actor) =>
        new(actor.GetUserId(), request.Email);

    public static Guid GetUserId(this ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
