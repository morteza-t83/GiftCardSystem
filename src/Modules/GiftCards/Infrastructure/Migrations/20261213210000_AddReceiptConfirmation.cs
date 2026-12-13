using Microsoft.EntityFrameworkCore.Migrations;

namespace GiftCardSystem.GiftCards.Infrastructure.Migrations;

public partial class AddReceiptConfirmation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ConfirmedAt", schema: "gift_cards", table: "Issuances", nullable: true);
        migrationBuilder.AddColumn<int>(
            name: "AwardedPoints", schema: "gift_cards", table: "Issuances", nullable: false, defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ConfirmedAt", schema: "gift_cards", table: "Issuances");
        migrationBuilder.DropColumn(name: "AwardedPoints", schema: "gift_cards", table: "Issuances");
    }
}
