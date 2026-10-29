using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;

namespace ForgeStock.Application.Tests;

public sealed class InventoryStockHealthQueryTests
{
    [Fact]
    public async Task LowStockListAsync_ValidFilterReturnsPagedResults()
    {
        var item = new LowStockReportItem(
            Guid.NewGuid(),
            "SKU-1",
            "Widget",
            Guid.NewGuid(),
            "WH-1",
            "Main warehouse",
            10m,
            8m,
            2m,
            5m,
            3m);

        var page = new PagedResult<LowStockReportItem>(
            [item], 1, 20, 1);

        var store = new FakeReadStore(page, EmptyValuation());
        var service = new LowStockReportQueryService(store);

        var filter = new StockHealthReportFilter(
            null, null, 1, 20);

        var result = await service.ListAsync(filter);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Single(result.Value.Items);
        Assert.Equal(3m, result.Value.Items[0].ShortageQuantity);
        Assert.Equal(filter, store.LastLowStockFilter);
    }

    [Fact]
    public async Task ValuationGetAsync_ReturnsPageAndWholeReportTotal()
    {
        var item = new InventoryValuationItem(
            Guid.NewGuid(),
            "SKU-1",
            "Widget",
            Guid.NewGuid(),
            "WH-1",
            "Main warehouse",
            10m,
            4m,
            2.5m,
            25m);

        var valuation = new InventoryValuationReport(
            new PagedResult<InventoryValuationItem>(
                [item], 1, 20, 1),
            TotalInventoryValue: 25m);

        var store = new FakeReadStore(
            EmptyLowStock(), valuation);

        var service = new InventoryValuationReportQueryService(store);

        var result = await service.GetAsync(
            new StockHealthReportFilter(null, null, 1, 20));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal(25m, result.Value.TotalInventoryValue);
        Assert.Single(result.Value.Page.Items);
    }

    [Fact]
    public async Task ListAsync_InvalidPageSizeDoesNotQueryStore()
    {
        var store = new FakeReadStore(
            EmptyLowStock(), EmptyValuation());

        var service = new LowStockReportQueryService(store);

        var result = await service.ListAsync(
            new StockHealthReportFilter(
                null, null, Page: 1, PageSize: 101));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastLowStockFilter);
    }

    [Fact]
    public async Task ValuationGetAsync_RejectsEmptyProductId()
    {
        var store = new FakeReadStore(
            EmptyLowStock(), EmptyValuation());

        var service = new InventoryValuationReportQueryService(store);

        var result = await service.GetAsync(
            new StockHealthReportFilter(
                Guid.Empty, null, Page: 1, PageSize: 20));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(store.LastValuationFilter);
    }

    private static PagedResult<LowStockReportItem> EmptyLowStock() =>
        new([], 1, 20, 0);

    private static InventoryValuationReport EmptyValuation() =>
        new(
            new PagedResult<InventoryValuationItem>([], 1, 20, 0),
            0m);

    private sealed class FakeReadStore(
        PagedResult<LowStockReportItem> lowStock,
        InventoryValuationReport valuation)
        : IInventoryStockHealthReadStore
    {
        public StockHealthReportFilter? LastLowStockFilter { get; private set; }

        public StockHealthReportFilter? LastValuationFilter { get; private set; }

        public Task<PagedResult<LowStockReportItem>> ListLowStockAsync(
            StockHealthReportFilter filter,
            CancellationToken cancellationToken)
        {
            LastLowStockFilter = filter;
            return Task.FromResult(lowStock);
        }

        public Task<InventoryValuationReport> GetValuationAsync(
            StockHealthReportFilter filter,
            CancellationToken cancellationToken)
        {
            LastValuationFilter = filter;
            return Task.FromResult(valuation);
        }
    }
}
