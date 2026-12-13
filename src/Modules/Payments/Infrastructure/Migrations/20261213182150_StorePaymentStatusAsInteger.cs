using Microsoft.EntityFrameworkCore.Migrations;

namespace GiftCardSystem.Payments.Infrastructure.Migrations;

public partial class StorePaymentStatusAsInteger : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        ConvertStatuses(migrationBuilder, "integer", """
            CASE "Status" WHEN 'Pending' THEN 0 WHEN 'Succeeded' THEN 1 WHEN 'Failed' THEN 2 END
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        ConvertStatuses(migrationBuilder, "text", """
            CASE "Status" WHEN 0 THEN 'Pending' WHEN 1 THEN 'Succeeded' WHEN 2 THEN 'Failed' END
            """);

    private static void ConvertStatuses(MigrationBuilder migrationBuilder, string columnType, string conversion) =>
        migrationBuilder.Sql($"""
            ALTER TABLE payments."PaymentAttempts" ALTER COLUMN "Status" TYPE {columnType} USING ({conversion});
            ALTER TABLE payments."SimulatedPayments" ALTER COLUMN "Status" TYPE {columnType} USING ({conversion});
            """);
}
