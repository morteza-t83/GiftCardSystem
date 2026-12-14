using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class OrderTests
{
    [Fact]
    public void RecordIssuance_ShouldAwaitReceiptConfirmation_WhenOrderIsPaid()
    {
        // Arrange
        var order = CreateOrder(OrderStatus.Paid);

        // Act
        order.RecordIssuance();

        // Assert
        Assert.Equal(OrderStatus.AwaitingReceiptConfirmation, order.Status);
    }

    [Theory]
    [InlineData(OrderStatus.AwaitingPayment)]
    [InlineData(OrderStatus.AwaitingReceiptConfirmation)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    public void RecordIssuance_ShouldRejectTransition_WhenOrderCannotRecordNewIssuance(OrderStatus orderStatus)
    {
        // Arrange
        var order = CreateOrder(orderStatus);

        // Act
        var failure = Record.Exception(order.RecordIssuance);

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }

    [Fact]
    public void TryCancelForReplacement_ShouldRejectCancellation_WhenPaymentIsUnresolved()
    {
        // Arrange
        var order = CreateOrder(OrderStatus.AwaitingPayment);
        CartItem[] changedItems = [new(Guid.NewGuid(), 10_000, 2)];

        // Act
        var failure = Record.Exception(() =>
            order.TryCancelForReplacement(changedItems, 0, 0, hasUnresolvedPayment: true));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Equal(OrderStatus.AwaitingPayment, order.Status);
    }

    private static Order CreateOrder(OrderStatus status) =>
        new(Guid.NewGuid(), Guid.NewGuid(), status, 0, new(10_000, 500, 0, 10_500), [new(10_000, 1)]);
}
