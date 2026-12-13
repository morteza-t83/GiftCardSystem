using System.Data.Common;
using GiftCardSystem.Purchasing.Contracts;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GiftCardSystem.IntegrationTests;

internal sealed class FailReceiptCompletion : DbCommandInterceptor
{
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.StartsWith("UPDATE purchasing.\"Orders\"", StringComparison.Ordinal)
            && command.Parameters.Cast<DbParameter>().Any(parameter => Equals(parameter.Value, (int)OrderStatus.Completed)))
        {
            throw new InvalidOperationException("Simulated failure after saving receipt confirmation, points, and completion.");
        }

        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }
}
