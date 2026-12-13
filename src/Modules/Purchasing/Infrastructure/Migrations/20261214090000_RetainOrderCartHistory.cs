using Microsoft.EntityFrameworkCore.Migrations;

namespace GiftCardSystem.Purchasing.Infrastructure.Migrations;

public partial class RetainOrderCartHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropForeignKey(
            name: "FK_Orders_Carts_CartId",
            schema: "purchasing",
            table: "Orders");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddForeignKey(
            name: "FK_Orders_Carts_CartId",
            schema: "purchasing",
            table: "Orders",
            column: "CartId",
            principalSchema: "purchasing",
            principalTable: "Carts",
            principalColumn: "CartId",
            onDelete: ReferentialAction.Restrict);
}
