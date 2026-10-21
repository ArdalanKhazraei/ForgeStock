
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForgeStock.Infrastructure.Persistence.Configurations;

public sealed class InventoryBalanceConfiguration
    : IEntityTypeConfiguration<InventoryBalance>
{
    public void Configure(EntityTypeBuilder<InventoryBalance> builder)
    {
        builder.ToTable("inventory_balances", table =>
        {
            table.HasCheckConstraint(
                "ck_inventory_balances_on_hand_nonnegative",
                "\"OnHandQuantity\" >= 0");

            table.HasCheckConstraint(
                "ck_inventory_balances_reserved_nonnegative",
                "\"ReservedQuantity\" >= 0");

            table.HasCheckConstraint(
                "ck_inventory_balances_reserved_lte_on_hand",
                "\"ReservedQuantity\" <= \"OnHandQuantity\"");
        });

        builder.HasKey(balance => balance.Id);

        builder.Property(balance => balance.OnHandQuantity)
            .HasPrecision(18, InventoryBalance.QuantityDecimalPlaces)
            .IsRequired();

        builder.Property(balance => balance.ReservedQuantity)
            .HasPrecision(18, InventoryBalance.QuantityDecimalPlaces)
            .IsRequired();

        builder.Property(balance => balance.Version)
            .IsConcurrencyToken()
            .IsRequired();

        // AvailableQuantity is calculated from the other two properties.
        builder.Ignore(balance => balance.AvailableQuantity);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(balance => balance.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(balance => balance.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(balance => new
            {
                balance.ProductId,
                balance.WarehouseId
            })
            .IsUnique()
            .HasDatabaseName("ux_inventory_balances_product_warehouse");
    }
}
