using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed record OrderReceiptResult(OrderStatus OrderStatus, ReceiptConfirmationInfo? Receipt);
