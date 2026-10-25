using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ForgeStock.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInventoryAuditActorAttribution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompletedByActorId",
                schema: "inventory",
                table: "stock_reservations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByActorId",
                schema: "inventory",
                table: "stock_reservations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActorId",
                schema: "inventory",
                table: "stock_movements",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedByActorId",
                schema: "inventory",
                table: "stock_reservations");

            migrationBuilder.DropColumn(
                name: "CreatedByActorId",
                schema: "inventory",
                table: "stock_reservations");

            migrationBuilder.DropColumn(
                name: "ActorId",
                schema: "inventory",
                table: "stock_movements");
        }
    }
}
