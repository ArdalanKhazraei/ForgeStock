using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;

namespace ForgeStock.Application.Tests;

public sealed class StockMovementSummaryQueryServiceTests
{
    [Fact]
    public async Task GetAsync_WhenValid_ReturnsSummary()
    {
        var fromUtc = DateTimeOffset.UtcNow.AddDays(-7);
        var toUtc = DateTimeOffset.UtcNow;

        var expected = new StockMovementSummaryOutput(
            fromUtc,
            toUtc,
            TotalMovementCount: 2,
            NetQuantityDelta: 7m,
            ByType:
            [
                new StockMovementTypeSummary(
                    ForgeStock.Domain.Entities.StockMovementType.Receipt,
                    MovementCount: 1,
                    QuantityDelta: 10m),
                new StockMovementTypeSummary(
                    ForgeStock.Domain.Entities.StockMovementType.Shipment,
                    MovementCount: 1,
                    QuantityDelta: -3m)
            ]);

        var store = new FakeReadStore(expected);
        var service = new StockMovementSummaryQueryService(store);

        var filter = new StockMovementSummaryFilter(fromUtc, toUtc);

        var result = await service.GetAsync(filter);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal(2, result.Value.TotalMovementCount);
        Assert.Equal(7m, result.Value.NetQuantityDelta);
        Assert.Equal(filter, store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenDateRangeIsReversed_ReturnsInvalidWithoutQueryingStore()
    {
        var store = new FakeReadStore(
            new StockMovementSummaryOutput(
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                0,
                0m,
                []));

        var service = new StockMovementSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockMovementSummaryFilter(
                FromUtc: DateTimeOffset.UtcNow,
                ToUtc: DateTimeOffset.UtcNow.AddDays(-1)));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenProductIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var now = DateTimeOffset.UtcNow;
        var store = new FakeReadStore(
            new StockMovementSummaryOutput(now, now, 0, 0m, []));

        var service = new StockMovementSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockMovementSummaryFilter(
                now,
                now,
                ProductId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    private sealed class FakeReadStore(
        StockMovementSummaryOutput result)
        : IStockMovementSummaryReadStore
    {
        public StockMovementSummaryFilter? LastFilter { get; private set; }

        public Task<StockMovementSummaryOutput> GetAsync(
            StockMovementSummaryFilter filter,
            CancellationToken cancellationToken)
        {
            LastFilter = filter;
            return Task.FromResult(result);
        }
    }
}
