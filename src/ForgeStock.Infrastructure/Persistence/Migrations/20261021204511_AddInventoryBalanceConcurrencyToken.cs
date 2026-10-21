using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForgeStock.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryBalanceConcurrencyToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                schema: "inventory",
                table: "inventory_balances",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE inventory.inventory_balances
                SET "Version" = gen_random_uuid()
                WHERE "Version" IS NULL;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "Version",
                schema: "inventory",
                table: "inventory_balances",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                schema: "inventory",
                table: "inventory_balances");
        }
    }
}
