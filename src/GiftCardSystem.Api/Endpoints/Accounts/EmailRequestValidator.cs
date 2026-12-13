using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Identity.Contracts;

namespace GiftCardSystem.Api.Endpoints.Accounts;

internal static class EmailRequestValidator
{
    public static IResult? Validate(EmailRequest request) =>
        AccountInputRules.IsValidEmail(request.Email) ? null : AccountInputRules.InvalidEmail.ToHttpResult();
}
