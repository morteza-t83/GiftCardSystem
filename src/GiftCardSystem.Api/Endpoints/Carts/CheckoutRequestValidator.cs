using GiftCardSystem.Api.Endpoints.Common;

namespace GiftCardSystem.Api.Endpoints.Carts;

internal static class CheckoutRequestValidator
{
    public static IResult? Validate(CheckoutRequest request) => request.Points switch
    {
        < 0 => ApiErrors.Result(400, "InvalidPointCount", "Points must be a nonnegative whole number."),
        > 0 => ApiErrors.Result(400, "CheckoutPointsNotSupported", "Checkout currently supports zero points."),
        _ => null
    };
}
