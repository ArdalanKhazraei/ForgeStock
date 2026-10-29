using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForgeStock.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockOperationIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "stock_operation_idempotency",
                schema: "inventory",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    QuantityDelta = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_operation_idempotency", x => x.OperationId);
                    table.ForeignKey(
                        name: "FK_stock_operation_idempotency_products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "inventory",
                        principalTable: "products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_operation_idempotency_warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "inventory",
                        principalTable: "warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stock_operation_idempotency_ProductId",
                schema: "inventory",
                table: "stock_operation_idempotency",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_operation_idempotency_WarehouseId",
                schema: "inventory",
                table: "stock_operation_idempotency",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stock_operation_idempotency",
                schema: "inventory");
        }
    }
}
