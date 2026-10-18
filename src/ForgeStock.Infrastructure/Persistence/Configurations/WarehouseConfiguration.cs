
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForgeStock.Infrastructure.Persistence.Configurations;

public sealed class WarehouseConfiguration
    : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("warehouses");

        builder.HasKey(warehouse => warehouse.Id);

        builder.Property(warehouse => warehouse.Code)
            .HasMaxLength(Warehouse.MaxCodeLength)
            .IsRequired();

        builder.Property(warehouse => warehouse.Name)
            .HasMaxLength(Warehouse.MaxNameLength)
            .IsRequired();

        builder.Property(warehouse => warehouse.IsActive)
            .IsRequired();

        builder.HasIndex(warehouse => warehouse.Code)
            .IsUnique()
            .HasDatabaseName("ux_warehouses_code");
    }
}
