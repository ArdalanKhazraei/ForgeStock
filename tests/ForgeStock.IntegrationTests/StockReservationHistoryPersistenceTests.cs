using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class StockReservationHistoryPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListAsync_AppliesCombinedFiltersIncludingLifecycleAndDates()
    {
        var product = new Product(
            "RES-HISTORY-001",
            "Reservation History Product");

        var otherProduct = new Product(
            "RES-HISTORY-002",
            "Other Reservation History Product");

        var warehouse = new Warehouse(
            "RES-HISTORY-WH",
            "Reservation History Warehouse");

        var fulfilled = new StockReservation(
            product.Id,
            warehouse.Id,
            4m,
            "RES-HISTORY-100");
        fulfilled.Fulfill();

        var cancelled = new StockReservation(
            product.Id,
            warehouse.Id,
            2m,
            "RES-HISTORY-200");
        cancelled.Cancel();

        var active = new StockReservation(
            product.Id,
            warehouse.Id,
            3m,
            "RES-HISTORY-100");

        var otherProductReservation = new StockReservation(
            otherProduct.Id,
            warehouse.Id,
            5m,
            "RES-HISTORY-100");
        otherProductReservation.Fulfill();

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(product, otherProduct);
            seedDb.Warehouses.Add(warehouse);
            seedDb.StockReservations.AddRange(
                fulfilled,
                cancelled,
                active,
                otherProductReservation);

            await seedDb.SaveChangesAsync();
        }

        var completedFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
        var completedToUtc = DateTimeOffset.UtcNow.AddMinutes(5);

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockReservationHistoryReadStore(queryDb);

        var result = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Reference: " RES-HISTORY-100 ",
                Status: StockReservationStatus.Fulfilled,
                CompletedFromUtc: completedFromUtc,
                CompletedToUtc: completedToUtc,
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.Single(result.Items);

        var item = result.Items[0];

        Assert.Equal(fulfilled.Id, item.Id);
        Assert.Equal(product.Id, item.ProductId);
        Assert.Equal(warehouse.Id, item.WarehouseId);
        Assert.Equal(4m, item.Quantity);
        Assert.Equal("RES-HISTORY-100", item.Reference);
        Assert.Equal(StockReservationStatus.Fulfilled, item.Status);
        Assert.NotNull(item.CompletedAtUtc);
        Assert.InRange(
            item.CompletedAtUtc!.Value,
            completedFromUtc,
            completedToUtc);

        // The query is read-only and must not track reservation entities.
        Assert.Empty(queryDb.ChangeTracker.Entries());
    }

    [Fact]
    public async Task ListAsync_OrdersAndPaginatesHistoryAndExcludesActiveFromCompletionFilters()
    {
        var product = new Product(
            "RES-PAGE-001",
            "Reservation Pagination Product");

        var warehouse = new Warehouse(
            "RES-PAGE-WH",
            "Reservation Pagination Warehouse");

        var active = new StockReservation(
            product.Id,
            warehouse.Id,
            1m,
            "RES-PAGE-ACTIVE");

        var fulfilled = new StockReservation(
            product.Id,
            warehouse.Id,
            2m,
            "RES-PAGE-FULFILLED");
        fulfilled.Fulfill();

        var cancelled = new StockReservation(
            product.Id,
            warehouse.Id,
            3m,
            "RES-PAGE-CANCELLED");
        cancelled.Cancel();

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.Add(product);
            seedDb.Warehouses.Add(warehouse);
            seedDb.StockReservations.AddRange(active, fulfilled, cancelled);

            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();

        var store = new EfStockReservationHistoryReadStore(queryDb);

        var fullHistory = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        Assert.Equal(3, fullHistory.TotalCount);
        Assert.Equal(1, fullHistory.TotalPages);
        Assert.Equal(3, fullHistory.Items.Count);

        Assert.Equal(
            fullHistory.Items
                .OrderByDescending(item => item.CreatedAtUtc)
                .ThenByDescending(item => item.Id)
                .Select(item => item.Id),
            fullHistory.Items.Select(item => item.Id));

        var pageOne = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Page: 1,
                PageSize: 1),
            CancellationToken.None);

        var pageTwo = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Page: 2,
                PageSize: 1),
            CancellationToken.None);

        var pageThree = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                Page: 3,
                PageSize: 1),
            CancellationToken.None);

        Assert.Equal(3, pageOne.TotalCount);
        Assert.Equal(3, pageOne.TotalPages);
        Assert.Single(pageOne.Items);
        Assert.Single(pageTwo.Items);
        Assert.Single(pageThree.Items);

        Assert.Equal(fullHistory.Items[0].Id, pageOne.Items[0].Id);
        Assert.Equal(fullHistory.Items[1].Id, pageTwo.Items[0].Id);
        Assert.Equal(fullHistory.Items[2].Id, pageThree.Items[0].Id);

        var completedFromUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
        var completedToUtc = DateTimeOffset.UtcNow.AddMinutes(5);

        var completedHistory = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                CompletedFromUtc: completedFromUtc,
                CompletedToUtc: completedToUtc,
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        Assert.Equal(2, completedHistory.TotalCount);
        Assert.All(
            completedHistory.Items,
            item =>
            {
                Assert.NotNull(item.CompletedAtUtc);
                Assert.InRange(
                    item.CompletedAtUtc!.Value,
                    completedFromUtc,
                    completedToUtc);
            });

        var futureCompletedHistory = await store.ListAsync(
            new StockReservationHistoryFilter(
                ProductId: product.Id,
                WarehouseId: warehouse.Id,
                CompletedFromUtc: DateTimeOffset.UtcNow.AddDays(1),
                Page: 1,
                PageSize: 10),
            CancellationToken.None);

        Assert.Empty(futureCompletedHistory.Items);
        Assert.Equal(0, futureCompletedHistory.TotalCount);
    }
}
