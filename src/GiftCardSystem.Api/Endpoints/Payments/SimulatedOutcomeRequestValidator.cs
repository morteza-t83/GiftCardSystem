using GiftCardSystem.Api.Endpoints.Common;
using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Endpoints.Payments;

internal static class SimulatedOutcomeRequestValidator
{
    public static IResult? Validate(SimulatedOutcomeRequest request) =>
        request.Outcome is PaymentStatus.Succeeded or PaymentStatus.Failed
            ? null
            : ApiErrors.Result(400, "InvalidPaymentOutcome", "Choose Succeeded or Failed.");
}
