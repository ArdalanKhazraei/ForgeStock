
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForgeStock.Infrastructure.Persistence.Configurations;

public sealed class StockReservationConfiguration
    : IEntityTypeConfiguration<StockReservation>
{
    public void Configure(EntityTypeBuilder<StockReservation> builder)
    {
        builder.ToTable("stock_reservations", table =>
        {
            table.HasCheckConstraint(
                "ck_stock_reservations_quantity_positive",
                "\"Quantity\" > 0");

            table.HasCheckConstraint(
                "ck_stock_reservations_lifecycle",
                """
                ("Status" = 1 AND "CompletedAtUtc" IS NULL)
                OR
                ("Status" IN (2, 3) AND "CompletedAtUtc" IS NOT NULL)
                """);
        });

        builder.HasKey(reservation => reservation.Id);

        builder.Property(reservation => reservation.Quantity)
            .HasPrecision(18, StockReservation.QuantityDecimalPlaces)
            .IsRequired();

        builder.Property(reservation => reservation.Reference)
            .HasMaxLength(StockReservation.MaxReferenceLength)
            .IsRequired();

        builder.Property(reservation => reservation.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(reservation => reservation.CreatedAtUtc)
            .IsRequired();

        builder.Property(reservation => reservation.CompletedAtUtc);

        builder.Property(reservation => reservation.CreatedByActorId)
            .HasMaxLength(StockReservation.MaxActorIdLength);

        builder.Property(reservation => reservation.CompletedByActorId)
            .HasMaxLength(StockReservation.MaxActorIdLength);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(reservation => reservation.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Warehouse>()
            .WithMany()
            .HasForeignKey(reservation => reservation.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(reservation => new
            {
                reservation.ProductId,
                reservation.WarehouseId,
                reservation.Status
            })
            .HasDatabaseName("ix_stock_reservations_product_warehouse_status");

        builder.HasIndex(reservation => new
            {
                reservation.CreatedAtUtc,
                reservation.Id
            })
            .HasDatabaseName("ix_stock_reservations_created_time_id");

        builder.HasIndex(reservation => new
            {
                reservation.ProductId,
                reservation.WarehouseId,
                reservation.CreatedAtUtc,
                reservation.Id
            })
            .HasDatabaseName("ix_stock_reservations_product_warehouse_created_time_id");

        builder.HasIndex(reservation => new
            {
                reservation.CompletedAtUtc,
                reservation.Id
            })
            .HasDatabaseName("ix_stock_reservations_completed_time_id")
            .HasFilter("\"CompletedAtUtc\" IS NOT NULL");

        builder.HasIndex(reservation => reservation.Reference)
            .HasDatabaseName("ix_stock_reservations_reference");
    }
}
