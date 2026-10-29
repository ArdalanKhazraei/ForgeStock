using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForgeStock.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceReservationLifecycleInvariant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_reservations_lifecycle",
                schema: "inventory",
                table: "stock_reservations",
                sql: "(\"Status\" = 1 AND \"CompletedAtUtc\" IS NULL)\nOR\n(\"Status\" IN (2, 3) AND \"CompletedAtUtc\" IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_reservations_lifecycle",
                schema: "inventory",
                table: "stock_reservations");
        }
    }
}
