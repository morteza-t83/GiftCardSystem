using GiftCardSystem.Api.Endpoints.Mapping;
using GiftCardSystem.Api.Endpoints.Requests;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Validation;

internal static class AccountRequestValidators
{
    public static IResult? ValidateRegistration(RegisterRequest request)
    {
        if (!AccountInputRules.HasCredentials(request.Username, request.Password))
        {
            return AccountInputRules.InvalidRegistration.ToHttpResult();
        }

        return ValidateEmail(request.Email);
    }

    public static IResult? ValidateLogin(LoginRequest request) =>
        AccountInputRules.HasCredentials(request.Username, request.Password) ? null : ApiErrors.InvalidCredentials();

    public static IResult? ValidateEmailUpdate(EmailRequest request) => ValidateEmail(request.Email);

    private static IResult? ValidateEmail(string? email) =>
        AccountInputRules.IsValidEmail(email) ? null : AccountInputRules.InvalidEmail.ToHttpResult();
}
