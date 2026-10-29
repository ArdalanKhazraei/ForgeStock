using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForgeStock.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration
    : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", table =>
        {
            table.HasCheckConstraint(
                "ck_products_reorder_level_nonnegative",
                "\"ReorderLevel\" >= 0");

            table.HasCheckConstraint(
                "ck_products_standard_unit_cost_nonnegative",
                "\"StandardUnitCost\" >= 0");
        });

        builder.HasKey(product => product.Id);

        builder.Property(product => product.Sku)
            .HasMaxLength(Product.MaxSkuLength)
            .IsRequired();

        builder.Property(product => product.Name)
            .HasMaxLength(Product.MaxNameLength)
            .IsRequired();

        builder.Property(product => product.IsActive)
            .IsRequired();

        builder.Property(product => product.ReorderLevel)
            .HasPrecision(18, 3)
            .IsRequired();

        builder.Property(product => product.StandardUnitCost)
            .HasPrecision(18, 4)
            .IsRequired();

        builder.HasIndex(product => product.Sku)
            .IsUnique()
            .HasDatabaseName("ux_products_sku");
    }
}
