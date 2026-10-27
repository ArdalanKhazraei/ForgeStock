
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Operations;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryReconciliationCheckerTests
    : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CheckAsync_WhenBalancesMatchMovements_ReturnsNoMismatches()
    {
        var product = new Product(
            "RECON-MATCH-001",
            "Reconciliation Match Product");

        var warehouse = new Warehouse(
            "RECON-MATCH-WH",
            "Reconciliation Match Warehouse");

        var balance = new InventoryBalance(
            product.Id,
            warehouse.Id);

        balance.ReceiveStock(12m);
        balance.ShipStock(2m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);
            seedDb.InventoryBalances.Add(balance);

            seedDb.StockMovements.Add(
                new StockMovement(
                    product.Id,
                    warehouse.Id,
                    StockMovementType.Receipt,
                    12m,
                    "RECON-MATCH-RECEIPT",
                    Guid.NewGuid()));

            seedDb.StockMovements.Add(
                new StockMovement(
                    product.Id,
                    warehouse.Id,
                    StockMovementType.Shipment,
                    -2m,
                    "RECON-MATCH-SHIPMENT",
                    Guid.NewGuid()));

            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();

        var checker = new InventoryReconciliationChecker(queryDb);

        var report = await checker.CheckAsync(
            CancellationToken.None);

        Assert.Equal(0, report.MismatchCount);
        Assert.Empty(report.Samples);
    }

    [Fact]
    public async Task CheckAsync_WhenBalanceDiffersFromMovements_ReportsMismatch()
    {
        var product = new Product(
            "RECON-DIFF-001",
            "Reconciliation Difference Product");

        var warehouse = new Warehouse(
            "RECON-DIFF-WH",
            "Reconciliation Difference Warehouse");

        var balance = new InventoryBalance(
            product.Id,
            warehouse.Id);

        balance.ReceiveStock(10m);

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);
            seedDb.InventoryBalances.Add(balance);

            seedDb.StockMovements.Add(
                new StockMovement(
                    product.Id,
                    warehouse.Id,
                    StockMovementType.Receipt,
                    7m,
                    "RECON-DIFF-RECEIPT",
                    Guid.NewGuid()));

            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();

        var checker = new InventoryReconciliationChecker(queryDb);

        var report = await checker.CheckAsync(
            CancellationToken.None);

        Assert.Equal(1, report.MismatchCount);

        var mismatch = Assert.Single(report.Samples);

        Assert.Equal(product.Id, mismatch.ProductId);
        Assert.Equal(warehouse.Id, mismatch.WarehouseId);
        Assert.Equal(10m, mismatch.BalanceOnHandQuantity);
        Assert.Equal(7m, mismatch.MovementQuantityTotal);
        Assert.Equal(3m, mismatch.Difference);
    }

    [Fact]
    public async Task CheckAsync_WhenMovementsHaveNoBalance_ReportsMismatch()
    {
        var product = new Product(
            "RECON-NOBAL-001",
            "Reconciliation Missing Balance Product");

        var warehouse = new Warehouse(
            "RECON-NOBAL-WH",
            "Reconciliation Missing Balance Warehouse");

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);

            seedDb.StockMovements.Add(
                new StockMovement(
                    product.Id,
                    warehouse.Id,
                    StockMovementType.Receipt,
                    4m,
                    "RECON-NOBAL-RECEIPT",
                    Guid.NewGuid()));

            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();

        var checker = new InventoryReconciliationChecker(queryDb);

        var report = await checker.CheckAsync(
            CancellationToken.None);

        Assert.Equal(1, report.MismatchCount);

        var mismatch = Assert.Single(report.Samples);

        Assert.Equal(product.Id, mismatch.ProductId);
        Assert.Equal(warehouse.Id, mismatch.WarehouseId);
        Assert.Equal(0m, mismatch.BalanceOnHandQuantity);
        Assert.Equal(4m, mismatch.MovementQuantityTotal);
        Assert.Equal(-4m, mismatch.Difference);
    }
}
