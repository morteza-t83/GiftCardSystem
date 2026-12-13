using Microsoft.EntityFrameworkCore.Migrations;

namespace GiftCardSystem.Loyalty.Infrastructure.Migrations;

public partial class AddPointReservations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PointReservations",
            schema: "loyalty",
            columns: table => new
            {
                PaymentAttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PointReservations", row => row.PaymentAttemptId);
                table.ForeignKey("FK_PointReservations_Accounts_UserId", row => row.UserId,
                    principalSchema: "loyalty", principalTable: "Accounts", principalColumn: "UserId", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PointReservations_UserId", schema: "loyalty", table: "PointReservations", column: "UserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "PointReservations", schema: "loyalty");
    }
}
