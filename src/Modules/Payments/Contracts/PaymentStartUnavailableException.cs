namespace GiftCardSystem.Payments.Contracts;

public sealed class PaymentStartUnavailableException(Exception? innerException = null)
    : Exception("The simulator start response is unavailable.", innerException);
