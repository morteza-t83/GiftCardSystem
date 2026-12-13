using GiftCardSystem.Api.Endpoints.Common;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal static class QuoteCartRequestValidator
{
    public static IResult? Validate(QuoteCartRequest request) =>
        request.Points < 0
            ? ApiErrors.Result(400, "InvalidPointCount", "Points must be a nonnegative whole number.")
            : null;
}
