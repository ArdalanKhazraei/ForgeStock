using ForgeStock.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForgeStock.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ForgeStockDbContext))]
[Migration("20261026150000_AddProductStockPolicy")]
public partial class AddProductStockPolicy : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "ReorderLevel",
            schema: "inventory",
            table: "products",
            type: "numeric(18,3)",
            precision: 18,
            scale: 3,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "StandardUnitCost",
            schema: "inventory",
            table: "products",
            type: "numeric(18,4)",
            precision: 18,
            scale: 4,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddCheckConstraint(
            name: "ck_products_reorder_level_nonnegative",
            schema: "inventory",
            table: "products",
            sql: "\"ReorderLevel\" >= 0");

        migrationBuilder.AddCheckConstraint(
            name: "ck_products_standard_unit_cost_nonnegative",
            schema: "inventory",
            table: "products",
            sql: "\"StandardUnitCost\" >= 0");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_products_reorder_level_nonnegative",
            schema: "inventory",
            table: "products");

        migrationBuilder.DropCheckConstraint(
            name: "ck_products_standard_unit_cost_nonnegative",
            schema: "inventory",
            table: "products");

        migrationBuilder.DropColumn(
            name: "ReorderLevel",
            schema: "inventory",
            table: "products");

        migrationBuilder.DropColumn(
            name: "StandardUnitCost",
            schema: "inventory",
            table: "products");
    }
}
