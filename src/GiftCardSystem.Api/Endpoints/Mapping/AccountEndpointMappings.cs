using System.Security.Claims;
using GiftCardSystem.Api.Endpoints.Requests;
using GiftCardSystem.Api.Endpoints.Responses;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Mapping;

internal static class AccountEndpointMappings
{
    public static RegisterUserCommand ToCommand(this RegisterRequest request) =>
        new(request.Username!, request.Password!, request.Email);

    public static LoginCredentials ToCredentials(this LoginRequest request) =>
        new(request.Username!, request.Password!);

    public static SetNotificationEmailCommand ToCommand(this EmailRequest request, ClaimsPrincipal actor) =>
        new(actor.GetUserId(), request.Email);

    public static Guid GetUserId(this ClaimsPrincipal actor) =>
        Guid.Parse(actor.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static LoginResponse ToResponse(this IssuedAccessToken token) =>
        new("Bearer", token.Value, token.ExpiresInSeconds);

    public static IResult ToHttpResult(this AccountError error) =>
        ApiErrors.Result(error.Code switch
        {
            "UserNotFound" => 404,
            "DuplicateUsername" or "AccountChanged" => 409,
            _ => 400
        }, error.Code, error.Message);
}
