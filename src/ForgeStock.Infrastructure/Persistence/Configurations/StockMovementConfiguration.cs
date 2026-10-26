
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForgeStock.Infrastructure.Persistence.Configurations;

public sealed class StockMovementConfiguration
    : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("stock_movements", table =>
        {
            table.HasCheckConstraint(
                "ck_stock_movements_delta_nonzero",
                "\"QuantityDelta\" <> 0");

            table.HasCheckConstraint(
                "ck_stock_movements_type_delta_sign",
                """
                ("Type" = 1 AND "QuantityDelta" > 0)
                OR ("Type" = 2 AND "QuantityDelta" < 0)
                OR ("Type" = 3)
                OR ("Type" = 4 AND "QuantityDelta" > 0)
                OR ("Type" = 5 AND "QuantityDelta" < 0)
                """);

            table.HasCheckConstraint(
                "ck_stock_movements_transfer_related_warehouse",
                """
                (
                    "Type" IN (4, 5)
                    AND "RelatedWarehouseId" IS NOT NULL
                    AND "RelatedWarehouseId" <> "WarehouseId"
                )
                OR
                (
                    "Type" NOT IN (4, 5)
                    AND "RelatedWarehouseId" IS NULL
                )
                """);
        });

        builder.HasKey(movement => movement.Id);

        builder.Property(movement => movement.Type)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(movement => movement.QuantityDelta)
            .HasPrecision(18, StockMovement.QuantityDecimalPlaces)
            .IsRequired();

        builder.Property(movement => movement.Reference)
            .HasMaxLength(StockMovement.MaxReferenceLength)
            .IsRequired();

        builder.Property(movement => movement.OperationId)
            .IsRequired();

        builder.Property(movement => movement.OccurredAtUtc)
            .IsRequired();

        builder.Property(movement => movement.ActorId)
            .HasMaxLength(StockMovement.MaxActorIdLength);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(movement => movement.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(movement => movement.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(movement => movement.RelatedWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(movement => new
            {
                movement.ProductId,
                movement.WarehouseId,
                movement.OccurredAtUtc,
                movement.Id
            })
            .HasDatabaseName("ix_stock_movements_product_warehouse_time_id");

        builder.HasIndex(movement => new
            {
                movement.OccurredAtUtc,
                movement.Id
            })
            .HasDatabaseName("ix_stock_movements_time_id");

        builder.HasIndex(movement => movement.OperationId)
            .HasDatabaseName("ix_stock_movements_operation_id");

        builder.HasIndex(movement => movement.Reference)
            .HasDatabaseName("ix_stock_movements_reference");
        
        builder.HasIndex(movement => new
            {
                movement.OccurredAtUtc,
                movement.WarehouseId,
                movement.RelatedWarehouseId,
                movement.ProductId
            })
            .HasDatabaseName("ix_stock_movements_transfer_out_reporting")
            .HasFilter("\"Type\" = 5");

            }
}
