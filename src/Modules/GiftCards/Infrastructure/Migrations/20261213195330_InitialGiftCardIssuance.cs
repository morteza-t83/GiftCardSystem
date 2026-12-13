using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GiftCardSystem.GiftCards.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialGiftCardIssuance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "gift_cards");

            migrationBuilder.CreateTable(
                name: "Issuances",
                schema: "gift_cards",
                columns: table => new
                {
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Issuances", x => x.OrderId);
                });

            migrationBuilder.CreateTable(
                name: "GiftCards",
                schema: "gift_cards",
                columns: table => new
                {
                    Code = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GiftCards", x => x.Code);
                    table.ForeignKey(
                        name: "FK_GiftCards_Issuances_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "gift_cards",
                        principalTable: "Issuances",
                        principalColumn: "OrderId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GiftCards_OrderId",
                schema: "gift_cards",
                table: "GiftCards",
                column: "OrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GiftCards",
                schema: "gift_cards");

            migrationBuilder.DropTable(
                name: "Issuances",
                schema: "gift_cards");
        }
    }
}
