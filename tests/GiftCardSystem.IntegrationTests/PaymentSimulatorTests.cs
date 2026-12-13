using GiftCardSystem.Payments.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PaymentSimulatorTests
{
    [Fact]
    public async Task Start_ShouldReturnSamePayment_WhenRequestsRaceWithSameAmount()
    {
        // Arrange
        using var app = new GiftCardApplication();
        var simulator = app.Services.GetRequiredService<IPaymentSimulator>();
        var command = new StartPaymentCommand(Guid.NewGuid(), 21_000);

        // Act
        var results = await Task.WhenAll(simulator.StartAsync(command, default), simulator.StartAsync(command, default));

        // Assert
        Assert.All(results, result => Assert.Equal(
            new SimulatedPayment(command.PaymentAttemptId, 21_000, PaymentStatus.Pending), result));
    }

    [Fact]
    public async Task Start_ShouldRejectDifferentAmount_WhenIdentifierAlreadyExists()
    {
        // Arrange
        using var app = new GiftCardApplication();
        var simulator = app.Services.GetRequiredService<IPaymentSimulator>();
        var command = new StartPaymentCommand(Guid.NewGuid(), 21_000);
        var existing = await simulator.StartAsync(command, default);

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            simulator.StartAsync(command with { Amount = 22_000 }, default));

        // Assert
        Assert.Equal(existing, await simulator.StartAsync(command, default));
    }

    [Fact]
    public async Task Start_ShouldReturnDurablePayment_WhenHostRestarts()
    {
        // Arrange
        var command = new StartPaymentCommand(Guid.NewGuid(), 21_000);
        using (var app = new GiftCardApplication())
        {
            var simulator = app.Services.GetRequiredService<IPaymentSimulator>();
            await simulator.StartAsync(command, default);
            await simulator.SelectOutcomeAsync(command.PaymentAttemptId, PaymentStatus.Succeeded, default);
        }
        using var restarted = new GiftCardApplication();
        var restartedSimulator = restarted.Services.GetRequiredService<IPaymentSimulator>();

        // Act
        var recovered = await restartedSimulator.StartAsync(command, default);

        // Assert
        Assert.Equal(new SimulatedPayment(command.PaymentAttemptId, 21_000, PaymentStatus.Succeeded), recovered);
    }
}
