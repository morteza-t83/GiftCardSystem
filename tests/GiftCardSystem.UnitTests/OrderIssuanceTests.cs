using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class OrderIssuanceTests
{
    [Fact]
    public void RecordIssuance_ShouldAwaitReceiptConfirmation_WhenOrderIsPaid()
    {
        // Arrange
        var orderStatus = OrderStatus.Paid;

        // Act
        var next = Order.RecordIssuance(orderStatus);

        // Assert
        Assert.Equal(OrderStatus.AwaitingReceiptConfirmation, next);
    }

    [Theory]
    [InlineData(OrderStatus.AwaitingPayment)]
    [InlineData(OrderStatus.AwaitingReceiptConfirmation)]
    [InlineData(OrderStatus.Completed)]
    [InlineData(OrderStatus.Cancelled)]
    public void RecordIssuance_ShouldRejectTransition_WhenOrderCannotRecordNewIssuance(OrderStatus orderStatus)
    {
        // Arrange
        Action recordIssuance = () => Order.RecordIssuance(orderStatus);

        // Act
        var failure = Record.Exception(recordIssuance);

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }
}
