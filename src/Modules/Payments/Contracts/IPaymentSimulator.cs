namespace GiftCardSystem.Payments.Contracts;

public interface IPaymentSimulator
{
    Task<SimulatedPayment> StartAsync(StartPaymentCommand command, CancellationToken cancellationToken);
}
