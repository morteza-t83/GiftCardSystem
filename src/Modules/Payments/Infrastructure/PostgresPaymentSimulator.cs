using System.Data;
using GiftCardSystem.Payments.Contracts;
using Npgsql;

namespace GiftCardSystem.Payments.Infrastructure;

internal sealed class PostgresPaymentSimulator(NpgsqlDataSource dataSource) : IPaymentSimulator
{
    public async Task<SimulatedPayment> StartAsync(StartPaymentCommand command, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

            await using (var insert = new NpgsqlCommand("""
                INSERT INTO payments."SimulatedPayments" ("PaymentAttemptId", "Amount", "Status")
                VALUES ($1, $2, $3)
                ON CONFLICT ("PaymentAttemptId") DO NOTHING
                """, connection, transaction))
            {
                insert.Parameters.Add(new() { Value = command.PaymentAttemptId });
                insert.Parameters.Add(new() { Value = command.Amount });
                insert.Parameters.Add(new() { Value = (int)PaymentStatus.Pending });
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            // A second statement sees the committed winner even when the insert waited on a concurrent start.
            var payment = await ReadAsync(connection, transaction, command.PaymentAttemptId, cancellationToken);
            if (payment.Amount != command.Amount)
            {
                throw new InvalidOperationException("The simulator payment already has a different amount.");
            }

            await transaction.CommitAsync(cancellationToken);
            return payment;
        }
        catch (NpgsqlException error) when (error.IsTransient)
        {
            throw new PaymentStartUnavailableException(error);
        }
        catch (TimeoutException error)
        {
            throw new PaymentStartUnavailableException(error);
        }
    }

    public async Task<SimulatedOutcomeSelection> SelectOutcomeAsync(
        Guid attemptId, PaymentStatus outcome, CancellationToken cancellationToken)
    {
        if (outcome is not (PaymentStatus.Succeeded or PaymentStatus.Failed))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await using var update = new NpgsqlCommand("""
            UPDATE payments."SimulatedPayments" SET "Status" = $2
            WHERE "PaymentAttemptId" = $1 AND "Status" = $3
            """, connection, transaction);
        update.Parameters.Add(new() { Value = attemptId });
        update.Parameters.Add(new() { Value = (int)outcome });
        update.Parameters.Add(new() { Value = (int)PaymentStatus.Pending });
        await update.ExecuteNonQueryAsync(cancellationToken);
        var payment = await ReadAsync(connection, transaction, attemptId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(payment, Conflicts: payment.Status != outcome);
    }

    private static async Task<SimulatedPayment> ReadAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, Guid attemptId, CancellationToken cancellationToken)
    {
        await using var select = new NpgsqlCommand("""
            SELECT "Amount", "Status" FROM payments."SimulatedPayments" WHERE "PaymentAttemptId" = $1
            """, connection, transaction);
        select.Parameters.Add(new() { Value = attemptId });
        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("The simulator payment was not found.");
        }

        return new(attemptId, reader.GetInt64(0), (PaymentStatus)reader.GetInt32(1));
    }
}
