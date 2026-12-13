using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.IntegrationTests;

internal sealed class ModifySimulationResponse(
    IPaymentSimulator simulator, Func<SimulatedPayment, CancellationToken, Task<SimulatedPayment>> modify) : IPaymentSimulator
{
    public async Task<SimulatedPayment> StartAsync(StartPaymentCommand command, CancellationToken cancellationToken)
    {
        var payment = await simulator.StartAsync(command, cancellationToken);
        return payment.Status == PaymentStatus.Pending ? payment : await modify(payment, cancellationToken);
    }

    public Task<SimulatedOutcomeSelection> SelectOutcomeAsync(Guid attemptId, PaymentStatus outcome, CancellationToken cancellationToken) =>
        simulator.SelectOutcomeAsync(attemptId, outcome, cancellationToken);
}
