using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForgeStock.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHistoryQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stock_movements_product_warehouse_time",
                schema: "inventory",
                table: "stock_movements");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_completed_time_id",
                schema: "inventory",
                table: "stock_reservations",
                columns: new[] { "CompletedAtUtc", "Id" },
                filter: "\"CompletedAtUtc\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_created_time_id",
                schema: "inventory",
                table: "stock_reservations",
                columns: new[] { "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_product_warehouse_created_time_id",
                schema: "inventory",
                table: "stock_reservations",
                columns: new[] { "ProductId", "WarehouseId", "CreatedAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_product_warehouse_time_id",
                schema: "inventory",
                table: "stock_movements",
                columns: new[] { "ProductId", "WarehouseId", "OccurredAtUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_time_id",
                schema: "inventory",
                table: "stock_movements",
                columns: new[] { "OccurredAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stock_reservations_completed_time_id",
                schema: "inventory",
                table: "stock_reservations");

            migrationBuilder.DropIndex(
                name: "ix_stock_reservations_created_time_id",
                schema: "inventory",
                table: "stock_reservations");

            migrationBuilder.DropIndex(
                name: "ix_stock_reservations_product_warehouse_created_time_id",
                schema: "inventory",
                table: "stock_reservations");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_product_warehouse_time_id",
                schema: "inventory",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_time_id",
                schema: "inventory",
                table: "stock_movements");

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_product_warehouse_time",
                schema: "inventory",
                table: "stock_movements",
                columns: new[] { "ProductId", "WarehouseId", "OccurredAtUtc" });
        }
    }
}
