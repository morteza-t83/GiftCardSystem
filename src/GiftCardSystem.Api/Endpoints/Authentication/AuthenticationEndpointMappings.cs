using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Identity.Contracts.Registration;

namespace GiftCardSystem.Api.Endpoints.Authentication;

internal static class AuthenticationEndpointMappings
{
    public static RegisterUserCommand ToCommand(this RegisterRequest request) =>
        new(request.Username!, request.Password!, request.Email);

    public static LoginCredentials ToCredentials(this LoginRequest request) =>
        new(request.Username!, request.Password!);

    public static LoginResponse ToResponse(this IssuedAccessToken token) =>
        new("Bearer", token.Value, token.ExpiresInSeconds);
}
