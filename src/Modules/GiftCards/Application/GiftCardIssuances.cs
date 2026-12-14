using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.GiftCards.Domain;
using GiftCardSystem.GiftCards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GiftCardSystem.GiftCards.Application;

internal sealed class GiftCardIssuances(GiftCardsDbContext database, TimeProvider clock) : IGiftCardIssuances
{
    public async Task<GiftCardIssuanceInfo?> FindAsync(Guid orderId, CancellationToken cancellationToken) =>
        await ReadAsync(orderId, cancellationToken) is { } issuance ? ToInfo(issuance) : null;

    public async Task<ReceiptConfirmationResult> ConfirmReceiptAsync(Guid orderId, int awardedPoints,
        CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Confirming receipt requires a transaction.");
        }

        var issuance = await ReadAsync(orderId, cancellationToken)
            ?? throw new InvalidOperationException("The locked order must have an issuance.");
        var created = issuance.ConfirmReceipt(awardedPoints, UtcNowAtDatabasePrecision());
        var receipt = issuance.Receipt!;
        if (created)
        {
            var updated = await database.Issuances.Where(row => row.OrderId == orderId && row.ConfirmedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.ConfirmedAt, receipt.ConfirmedAt)
                    .SetProperty(row => row.AwardedPoints, receipt.AwardedPoints), cancellationToken);
            if (updated != 1)
            {
                throw new InvalidOperationException("The locked order must have an unconfirmed issuance.");
            }
        }

        return new(new(receipt.ConfirmedAt, receipt.AwardedPoints), created);
    }

    public async Task<GiftCardIssuanceResult> IssueAsync(Guid orderId, IReadOnlyList<PurchasedCardItem> items,
        CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Issuing Gift Cards requires a transaction.");
        }

        if (await FindAsync(orderId, cancellationToken) is { } existing)
        {
            return new(existing, Created: false);
        }

        var issuedAt = UtcNowAtDatabasePrecision();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var issuance = GiftCardIssuance.Issue(orderId, items.Select(item => (item.Amount, item.Quantity)), issuedAt);
            var row = new GiftCardIssuanceRow
            {
                OrderId = issuance.OrderId,
                IssuedAt = issuance.IssuedAt,
                ExpiresAt = issuance.ExpiresAt,
                Cards = issuance.Cards.Select(card => new GiftCardRow { Code = card.Code, Amount = card.Amount }).ToList()
            };

            try
            {
                database.Issuances.Add(row);
                await database.SaveChangesAsync(cancellationToken);
                return new(ToInfo(issuance), Created: true);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: GiftCardsDbContext.CardCodeConstraint })
            {
                database.ChangeTracker.Clear();
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: GiftCardsDbContext.IssuanceOrderConstraint })
            {
                database.ChangeTracker.Clear();
                var recorded = await FindAsync(orderId, cancellationToken);
                if (recorded is null)
                {
                    throw;
                }

                return new(recorded, Created: false);
            }
        }
    }

    private async Task<GiftCardIssuance?> ReadAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var row = await database.Issuances.AsNoTracking().Include(issuance => issuance.Cards)
            .SingleOrDefaultAsync(issuance => issuance.OrderId == orderId, cancellationToken);
        return row is null ? null : new(row.OrderId, row.IssuedAt, row.ExpiresAt,
            row.Cards.Select(card => new GiftCard(card.Code, card.Amount)),
            row.ConfirmedAt is { } confirmedAt ? new(confirmedAt, row.AwardedPoints) : null);
    }

    private GiftCardIssuanceInfo ToInfo(GiftCardIssuance issuance)
    {
        var status = GiftCardValidity.StatusAt(issuance.ExpiresAt, clock.GetUtcNow());
        return new(issuance.OrderId, issuance.Cards.OrderBy(card => card.Amount).ThenBy(card => card.Code)
            .Select(card => new GiftCardInfo(card.Code, card.Amount, issuance.IssuedAt, issuance.ExpiresAt, status))
            .ToArray(), issuance.Receipt is { } receipt ? new(receipt.ConfirmedAt, receipt.AwardedPoints) : null);
    }

    private DateTimeOffset UtcNowAtDatabasePrecision()
    {
        var now = clock.GetUtcNow().ToUniversalTime();
        return now.AddTicks(-(now.Ticks % 10));
    }
}
