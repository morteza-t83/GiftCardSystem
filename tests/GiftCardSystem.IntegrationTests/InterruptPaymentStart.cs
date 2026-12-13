using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.IntegrationTests;

internal sealed class InterruptPaymentStart(IPaymentSimulator simulator, bool afterCommit) : IPaymentSimulator
{
    public List<StartPaymentCommand> Calls { get; } = [];

    public async Task<SimulatedPayment> StartAsync(StartPaymentCommand command, CancellationToken cancellationToken)
    {
        Calls.Add(command);
        if (Calls.Count == 1)
        {
            if (afterCommit)
            {
                await simulator.StartAsync(command, cancellationToken);
            }

            throw new PaymentStartUnavailableException();
        }

        return await simulator.StartAsync(command, cancellationToken);
    }

    public Task<SimulatedOutcomeSelection> SelectOutcomeAsync(Guid attemptId, PaymentStatus outcome, CancellationToken cancellationToken) =>
        simulator.SelectOutcomeAsync(attemptId, outcome, cancellationToken);
}
