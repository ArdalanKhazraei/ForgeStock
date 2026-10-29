using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;

namespace ForgeStock.Application.Tests;

public sealed class StockTransferSummaryQueryServiceTests
{
    [Fact]
    public async Task GetAsync_WhenValid_ReturnsSummary()
    {
        var fromUtc = DateTimeOffset.UtcNow.AddDays(-7);
        var toUtc = DateTimeOffset.UtcNow;
        var sourceId = Guid.NewGuid();
        var destinationId = Guid.NewGuid();

        var expected = new StockTransferSummaryOutput(
            fromUtc,
            toUtc,
            TotalTransferCount: 2,
            TotalQuantity: 7m,
            ByRoute:
            [
                new StockTransferRouteSummary(
                    sourceId,
                    destinationId,
                    TransferCount: 2,
                    TotalQuantity: 7m)
            ]);

        var store = new FakeReadStore(expected);
        var service = new StockTransferSummaryQueryService(store);
        var filter = new StockTransferSummaryFilter(
            fromUtc,
            toUtc,
            SourceWarehouseId: sourceId,
            DestinationWarehouseId: destinationId);

        var result = await service.GetAsync(filter);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.TotalTransferCount);
        Assert.Equal(7m, result.Value.TotalQuantity);
        Assert.Equal(filter, store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenDateRangeIsReversed_ReturnsInvalidWithoutQueryingStore()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockTransferSummaryOutput(now, now, 0, 0m, []));

        var service = new StockTransferSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockTransferSummaryFilter(
                now,
                now.AddDays(-1)));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenProductIdIsEmpty_ReturnsInvalid()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockTransferSummaryOutput(now, now, 0, 0m, []));

        var service = new StockTransferSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockTransferSummaryFilter(
                now,
                now,
                ProductId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenSourceWarehouseIdIsEmpty_ReturnsInvalid()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockTransferSummaryOutput(now, now, 0, 0m, []));

        var service = new StockTransferSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockTransferSummaryFilter(
                now,
                now,
                SourceWarehouseId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenDestinationWarehouseIdIsEmpty_ReturnsInvalid()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockTransferSummaryOutput(now, now, 0, 0m, []));

        var service = new StockTransferSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockTransferSummaryFilter(
                now,
                now,
                DestinationWarehouseId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenSourceAndDestinationAreSame_ReturnsInvalid()
    {
        var now = DateTimeOffset.UtcNow;
        var warehouseId = Guid.NewGuid();

        var store = new FakeReadStore(
            new StockTransferSummaryOutput(now, now, 0, 0m, []));

        var service = new StockTransferSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockTransferSummaryFilter(
                now,
                now,
                SourceWarehouseId: warehouseId,
                DestinationWarehouseId: warehouseId));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    private sealed class FakeReadStore(
        StockTransferSummaryOutput result)
        : IStockTransferSummaryReadStore
    {
        public StockTransferSummaryFilter? LastFilter { get; private set; }

        public Task<StockTransferSummaryOutput> GetAsync(
            StockTransferSummaryFilter filter,
            CancellationToken cancellationToken)
        {
            LastFilter = filter;
            return Task.FromResult(result);
        }
    }
}
