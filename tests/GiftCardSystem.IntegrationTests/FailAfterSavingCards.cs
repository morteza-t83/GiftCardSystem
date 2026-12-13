using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GiftCardSystem.IntegrationTests;

internal sealed class FailAfterSavingCards : SaveChangesInterceptor
{
    private int failNextSave = 1;

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref failNextSave, 0) == 1)
        {
            throw new InvalidOperationException("Simulated interruption after saving the issuance and its cards.");
        }

        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
