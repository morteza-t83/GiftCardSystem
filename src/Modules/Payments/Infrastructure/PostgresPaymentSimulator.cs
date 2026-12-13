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
                insert.Parameters.Add(new() { Value = nameof(PaymentStatus.Pending) });
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            // A second statement sees the committed winner even when the insert waited on a concurrent start.
            SimulatedPayment payment;
            await using (var select = new NpgsqlCommand("""
                SELECT "Amount", "Status" FROM payments."SimulatedPayments" WHERE "PaymentAttemptId" = $1
                """, connection, transaction))
            {
                select.Parameters.Add(new() { Value = command.PaymentAttemptId });
                await using var reader = await select.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new InvalidOperationException("The simulator payment could not be found after insert.");
                }

                var amount = reader.GetInt64(0);
                if (amount != command.Amount)
                {
                    throw new InvalidOperationException("The simulator payment already has a different amount.");
                }

                payment = new(command.PaymentAttemptId, amount, Enum.Parse<PaymentStatus>(reader.GetString(1)));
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
}
