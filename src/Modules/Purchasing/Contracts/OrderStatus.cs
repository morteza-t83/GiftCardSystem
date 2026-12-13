namespace GiftCardSystem.Purchasing.Contracts;

public enum OrderStatus
{
    AwaitingPayment = 0,
    Paid = 1,
    Cancelled = 2,
    AwaitingReceiptConfirmation = 3,
    Completed = 4
}
