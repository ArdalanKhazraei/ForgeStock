using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class StockReservationSummaryPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAsync_GroupsAndSumsMatchingReservations()
    {
        var product = new Product(
            "RES-SUMMARY-001",
            "Reservation summary product");

        var otherProduct = new Product(
            "RES-SUMMARY-002",
            "Other reservation summary product");

        var warehouse = new Warehouse(
            "RES-SUMMARY-WH",
            "Reservation summary warehouse");

        var active = new StockReservation(
            product.Id,
            warehouse.Id,
            1.25m,
            "RES-SUMMARY-ACTIVE");

        var fulfilled = new StockReservation(
            product.Id,
            warehouse.Id,
            2.5m,
            "RES-SUMMARY-FULFILLED");
        fulfilled.Fulfill();

        var cancelled = new StockReservation(
            product.Id,
            warehouse.Id,
            3.75m,
            "RES-SUMMARY-CANCELLED");
        cancelled.Cancel();

        var otherProductReservation = new StockReservation(
            otherProduct.Id,
            warehouse.Id,
            50m,
            "RES-SUMMARY-OTHER");

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(product, otherProduct);
            seedDb.Warehouses.Add(warehouse);
            seedDb.StockReservations.AddRange(
                active,
                fulfilled,
                cancelled,
                otherProductReservation);

            await seedDb.SaveChangesAsync();
        }

        var reservations = new[]
        {
            active,
            fulfilled,
            cancelled
        };

        var fromUtc = reservations
            .Min(reservation => reservation.CreatedAtUtc)
            .AddMinutes(-1);

        var toUtc = reservations
            .Max(reservation => reservation.CreatedAtUtc)
            .AddMinutes(1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockReservationSummaryReadStore(queryDb);

        var result = await store.GetAsync(
            new StockReservationSummaryFilter(
                FromUtc: fromUtc,
                ToUtc: toUtc,
                ProductId: product.Id,
                WarehouseId: warehouse.Id),
            CancellationToken.None);

        Assert.Equal(fromUtc, result.FromUtc);
        Assert.Equal(toUtc, result.ToUtc);
        Assert.Equal(3, result.TotalReservationCount);
        Assert.Equal(7.5m, result.TotalQuantity);
        Assert.Equal(3, result.ByStatus.Count);

        var activeSummary = Assert.Single(
            result.ByStatus,
            item => item.Status == StockReservationStatus.Active);

        Assert.Equal(1, activeSummary.ReservationCount);
        Assert.Equal(1.25m, activeSummary.TotalQuantity);

        var fulfilledSummary = Assert.Single(
            result.ByStatus,
            item => item.Status == StockReservationStatus.Fulfilled);

        Assert.Equal(1, fulfilledSummary.ReservationCount);
        Assert.Equal(2.5m, fulfilledSummary.TotalQuantity);

        var cancelledSummary = Assert.Single(
            result.ByStatus,
            item => item.Status == StockReservationStatus.Cancelled);

        Assert.Equal(1, cancelledSummary.ReservationCount);
        Assert.Equal(3.75m, cancelledSummary.TotalQuantity);

        Assert.Equal(
            result.ByStatus
                .OrderBy(item => item.Status)
                .Select(item => item.Status),
            result.ByStatus.Select(item => item.Status));

        Assert.Empty(queryDb.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetAsync_WhenNoReservationsMatch_ReturnsZeroTotals()
    {
        var fromUtc = DateTimeOffset.UtcNow.AddDays(-2);
        var toUtc = DateTimeOffset.UtcNow.AddDays(-1);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockReservationSummaryReadStore(queryDb);

        var result = await store.GetAsync(
            new StockReservationSummaryFilter(fromUtc, toUtc),
            CancellationToken.None);

        Assert.Equal(0, result.TotalReservationCount);
        Assert.Equal(0m, result.TotalQuantity);
        Assert.Empty(result.ByStatus);
    }
}
