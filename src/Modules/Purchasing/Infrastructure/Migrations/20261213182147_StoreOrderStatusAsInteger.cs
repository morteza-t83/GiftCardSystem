using Microsoft.EntityFrameworkCore.Migrations;

namespace GiftCardSystem.Purchasing.Infrastructure.Migrations;

public partial class StoreOrderStatusAsInteger : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE purchasing."Orders" ALTER COLUMN "Status" TYPE integer
            USING (CASE "Status" WHEN 'AwaitingPayment' THEN 0 END);
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE purchasing."Orders" ALTER COLUMN "Status" TYPE text
            USING (CASE "Status" WHEN 0 THEN 'AwaitingPayment' END);
            """);
}
