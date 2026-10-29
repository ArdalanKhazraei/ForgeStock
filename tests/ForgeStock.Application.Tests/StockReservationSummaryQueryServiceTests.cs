using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Tests;

public sealed class StockReservationSummaryQueryServiceTests
{
    [Fact]
    public async Task GetAsync_WhenValid_ReturnsSummary()
    {
        var fromUtc = DateTimeOffset.UtcNow.AddDays(-7);
        var toUtc = DateTimeOffset.UtcNow;

        var expected = new StockReservationSummaryOutput(
            fromUtc,
            toUtc,
            TotalReservationCount: 3,
            TotalQuantity: 12m,
            ByStatus:
            [
                new StockReservationStatusSummary(
                    StockReservationStatus.Active,
                    ReservationCount: 1,
                    TotalQuantity: 2m),
                new StockReservationStatusSummary(
                    StockReservationStatus.Fulfilled,
                    ReservationCount: 1,
                    TotalQuantity: 4m),
                new StockReservationStatusSummary(
                    StockReservationStatus.Cancelled,
                    ReservationCount: 1,
                    TotalQuantity: 6m)
            ]);

        var store = new FakeReadStore(expected);
        var service = new StockReservationSummaryQueryService(store);

        var filter = new StockReservationSummaryFilter(fromUtc, toUtc);

        var result = await service.GetAsync(filter);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal(3, result.Value.TotalReservationCount);
        Assert.Equal(12m, result.Value.TotalQuantity);
        Assert.Equal(filter, store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenDateRangeIsReversed_ReturnsInvalidWithoutQueryingStore()
    {
        var now = DateTimeOffset.UtcNow;

        var store = new FakeReadStore(
            new StockReservationSummaryOutput(
                now,
                now,
                0,
                0m,
                []));

        var service = new StockReservationSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockReservationSummaryFilter(
                FromUtc: now,
                ToUtc: now.AddDays(-1)));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenProductIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var now = DateTimeOffset.UtcNow;

        var store = new FakeReadStore(
            new StockReservationSummaryOutput(now, now, 0, 0m, []));

        var service = new StockReservationSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockReservationSummaryFilter(
                now,
                now,
                ProductId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    [Fact]
    public async Task GetAsync_WhenWarehouseIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var now = DateTimeOffset.UtcNow;

        var store = new FakeReadStore(
            new StockReservationSummaryOutput(now, now, 0, 0m, []));

        var service = new StockReservationSummaryQueryService(store);

        var result = await service.GetAsync(
            new StockReservationSummaryFilter(
                now,
                now,
                WarehouseId: Guid.Empty));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastFilter);
    }

    private sealed class FakeReadStore(
        StockReservationSummaryOutput result)
        : IStockReservationSummaryReadStore
    {
        public StockReservationSummaryFilter? LastFilter { get; private set; }

        public Task<StockReservationSummaryOutput> GetAsync(
            StockReservationSummaryFilter filter,
            CancellationToken cancellationToken)
        {
            LastFilter = filter;
            return Task.FromResult(result);
        }
    }
}
