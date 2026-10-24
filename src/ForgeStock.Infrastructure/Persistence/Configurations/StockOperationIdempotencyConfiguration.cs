using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForgeStock.Infrastructure.Persistence.Configurations;

public sealed class StockOperationIdempotencyConfiguration
    : IEntityTypeConfiguration<StockOperationIdempotencyRecord>
{
    public void Configure(
        EntityTypeBuilder<StockOperationIdempotencyRecord> builder)
    {
        builder.ToTable("stock_operation_idempotency");

        builder.HasKey(item => item.OperationId)
            .HasName("pk_stock_operation_idempotency");

        builder.Property(item => item.OperationId)
            .ValueGeneratedNever();

        builder.Property(item => item.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(item => item.QuantityDelta)
            .HasPrecision(18, 3)
            .IsRequired();

        builder.Property(item => item.Reference)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(item => item.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(item => item.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(item => item.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        
        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(item => item.RelatedWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}