namespace GiftCardSystem.Payments.Contracts;

public interface IPaymentSimulator
{
    Task<SimulatedPayment> StartAsync(StartPaymentCommand command, CancellationToken cancellationToken);
    Task<SimulatedOutcomeSelection> SelectOutcomeAsync(Guid attemptId, PaymentStatus outcome, CancellationToken cancellationToken);
}
