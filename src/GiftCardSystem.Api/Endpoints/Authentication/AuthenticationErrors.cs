using GiftCardSystem.Api.Endpoints.Common;

namespace GiftCardSystem.Api.Endpoints.Authentication;

internal static class AuthenticationErrors
{
    public static IResult InvalidCredentials() =>
        ApiErrors.Result(401, "InvalidCredentials", "The username or password is incorrect.");
}
