using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Authentication;

internal static class AuthenticationRequestValidators
{
    public static IResult? ValidateRegistration(RegisterRequest request)
    {
        if (!AccountInputRules.HasCredentials(request.Username, request.Password))
        {
            return AccountInputRules.InvalidRegistration.ToHttpResult();
        }

        return AccountInputRules.IsValidEmail(request.Email) ? null : AccountInputRules.InvalidEmail.ToHttpResult();
    }

    public static IResult? ValidateLogin(LoginRequest request) =>
        AccountInputRules.HasCredentials(request.Username, request.Password) ? null : AuthenticationErrors.InvalidCredentials();
}
