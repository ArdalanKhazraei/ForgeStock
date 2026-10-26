
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;

namespace ForgeStock.Application.Tests;

public sealed class StockMovementTrendsQueryServiceTests
{
    [Fact]
    public async Task GetAsync_WhenValid_ReturnsTrendsAndForwardsFilter()
    {
        var fromUtc = new DateTimeOffset(
            2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

        var toUtc = fromUtc.AddDays(3);

        var expected = new StockMovementTrendsOutput(
            fromUtc,
            toUtc,
            [
                new StockMovementTrendBucket(
                    fromUtc,
                    ReceiptCount: 1,
                    ReceivedQuantity: 10m,
                    ShipmentCount: 1,
                    ShippedQuantity: 3m)
            ]);

        var filter = new StockMovementTrendsFilter(
            fromUtc,
            toUtc,
            ProductId: Guid.NewGuid(),
            WarehouseId: Guid.NewGuid());

        var store = new FakeReadStore(expected);
        var service = new StockMovementTrendsQueryService(store);

        var result = await service.GetAsync(filter);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal(expected, result.Value);
        Assert.Equal(filter, store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenRangeIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var fromUtc = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockMovementTrendsOutput(fromUtc, fromUtc, []));

        var service = new StockMovementTrendsQueryService(store);

        var result = await service.GetAsync(
            new StockMovementTrendsFilter(fromUtc, fromUtc));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenRangeIsReversed_ReturnsInvalidWithoutQueryingStore()
    {
        var toUtc = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockMovementTrendsOutput(toUtc, toUtc, []));

        var service = new StockMovementTrendsQueryService(store);

        var result = await service.GetAsync(
            new StockMovementTrendsFilter(
                FromUtc: toUtc,
                ToUtc: toUtc.AddDays(-1)));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenProductIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var fromUtc = DateTimeOffset.UtcNow;
        var toUtc = fromUtc.AddDays(1);

        var store = new FakeReadStore(
            new StockMovementTrendsOutput(fromUtc, toUtc, []));

        var service = new StockMovementTrendsQueryService(store);

        var result = await service.GetAsync(
            new StockMovementTrendsFilter(
                fromUtc,
                toUtc,
                ProductId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenWarehouseIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var fromUtc = DateTimeOffset.UtcNow;
        var toUtc = fromUtc.AddDays(1);

        var store = new FakeReadStore(
            new StockMovementTrendsOutput(fromUtc, toUtc, []));

        var service = new StockMovementTrendsQueryService(store);

        var result = await service.GetAsync(
            new StockMovementTrendsFilter(
                fromUtc,
                toUtc,
                WarehouseId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    private sealed class FakeReadStore(
        StockMovementTrendsOutput result)
        : IStockMovementTrendsReadStore
    {
        public StockMovementTrendsFilter? LastFilter { get; private set; }

        public Task<StockMovementTrendsOutput> GetAsync(
            StockMovementTrendsFilter filter,
            CancellationToken cancellationToken)
        {
            LastFilter = filter;
            return Task.FromResult(result);
        }
    }
}
