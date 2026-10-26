
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ForgeStock.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ForgeStockDbContext))]
[Migration("20261026120000_AddTransferReportingIndex")]
public partial class AddTransferReportingIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ix_stock_movements_transfer_out_reporting",
            schema: "inventory",
            table: "stock_movements",
            columns: new[]
            {
                "OccurredAtUtc",
                "WarehouseId",
                "RelatedWarehouseId",
                "ProductId"
            },
            filter: "\"Type\" = 5");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_stock_movements_transfer_out_reporting",
            schema: "inventory",
            table: "stock_movements");
    }
}
