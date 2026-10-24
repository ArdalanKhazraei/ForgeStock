
using ForgeStock.Infrastructure.Persistence.Entities;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence;

public sealed class ForgeStockDbContext(
    DbContextOptions<ForgeStockDbContext> options)
    : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<InventoryBalance> InventoryBalances =>
        Set<InventoryBalance>();

    public DbSet<StockReservation> StockReservations =>
        Set<StockReservation>();

    public DbSet<StockMovement> StockMovements =>
        Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("inventory");

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ForgeStockDbContext).Assembly);
    }

    public DbSet<StockOperationIdempotencyRecord>
        StockOperationIdempotencyRecords =>
            Set<StockOperationIdempotencyRecord>();
}
