using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.GiftCards.Domain;
using GiftCardSystem.GiftCards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GiftCardSystem.GiftCards.Application;

internal sealed class GiftCardIssuances(GiftCardsDbContext database, TimeProvider clock) : IGiftCardIssuances
{
    public async Task<GiftCardIssuanceInfo?> FindAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var issuance = await database.Issuances.AsNoTracking().Include(row => row.Cards)
            .SingleOrDefaultAsync(row => row.OrderId == orderId, cancellationToken);
        return issuance is null ? null : ToInfo(issuance);
    }

    public async Task<ReceiptConfirmationResult> ConfirmReceiptAsync(Guid orderId, int awardedPoints,
        CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Confirming receipt requires a transaction.");
        }

        var issuance = await database.Issuances.AsNoTracking()
            .SingleAsync(row => row.OrderId == orderId, cancellationToken);
        if (ToReceipt(issuance) is { } existing)
        {
            return new(existing, Created: false);
        }

        // Match PostgreSQL timestamp precision so the first response and replay are identical.
        var now = clock.GetUtcNow().ToUniversalTime();
        var confirmedAt = now.AddTicks(-(now.Ticks % 10));
        var updated = await database.Issuances.Where(row => row.OrderId == orderId && row.ConfirmedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ConfirmedAt, confirmedAt)
                .SetProperty(row => row.AwardedPoints, awardedPoints), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("The locked order must have an unconfirmed issuance.");
        }

        return new(new(confirmedAt, awardedPoints), Created: true);
    }

    public async Task<GiftCardIssuanceInfo> IssueAsync(Guid orderId, IReadOnlyList<PurchasedCardItem> items,
        CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Issuing Gift Cards requires a transaction.");
        }

        // Match PostgreSQL timestamp precision before deriving validity or returning the initial collection.
        var now = clock.GetUtcNow().ToUniversalTime();
        var issuedAt = now.AddTicks(-(now.Ticks % 10));
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var codes = new HashSet<Guid>();
            var issuance = new GiftCardIssuanceRow
            {
                OrderId = orderId,
                IssuedAt = issuedAt,
                ExpiresAt = GiftCardValidity.ExpirationOf(issuedAt),
                Cards = items.SelectMany(item => Enumerable.Range(0, item.Quantity)
                    .Select(_ => new GiftCardRow { Code = CreateCode(codes), Amount = item.Amount })).ToList()
            };

            try
            {
                database.Issuances.Add(issuance);
                await database.SaveChangesAsync(cancellationToken);
                return ToInfo(issuance);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: GiftCardsDbContext.CardCodeConstraint })
            {
                // EF rolls the failed save back to its savepoint before reporting the collision.
                database.ChangeTracker.Clear();
            }
        }
    }

    private static Guid CreateCode(HashSet<Guid> codes)
    {
        Guid code;
        do
        {
            code = Guid.NewGuid();
        }
        while (!codes.Add(code));

        return code;
    }

    private static ReceiptConfirmationInfo? ToReceipt(GiftCardIssuanceRow issuance) =>
        issuance.ConfirmedAt is { } confirmedAt ? new(confirmedAt, issuance.AwardedPoints) : null;

    private GiftCardIssuanceInfo ToInfo(GiftCardIssuanceRow issuance)
    {
        var status = GiftCardValidity.StatusAt(issuance.ExpiresAt, clock.GetUtcNow());
        return new(issuance.OrderId, issuance.Cards.OrderBy(card => card.Amount).ThenBy(card => card.Code)
            .Select(card => new GiftCardInfo(card.Code, card.Amount, issuance.IssuedAt, issuance.ExpiresAt, status))
            .ToArray(), ToReceipt(issuance));
    }
}
