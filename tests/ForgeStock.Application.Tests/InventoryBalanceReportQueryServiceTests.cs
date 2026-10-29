
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;

namespace ForgeStock.Application.Tests;

public sealed class InventoryBalanceReportQueryServiceTests
{
    [Fact]
    public async Task ListAsync_WhenValid_ReturnsPagedReport()
    {
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        var item = new InventoryBalanceReportItem(
            productId,
            "SKU-001",
            "Test product",
            warehouseId,
            "WH-001",
            "Test warehouse",
            10m,
            3m,
            7m);

        var expectedPage = new PagedResult<InventoryBalanceReportItem>(
            [item],
            1,
            20,
            1);

        var store = new FakeReadStore(expectedPage);
        var service = new InventoryBalanceReportQueryService(store);

        var filter = new InventoryBalanceReportFilter(
            productId,
            warehouseId,
            1,
            20);

        var result = await service.ListAsync(filter);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Single(result.Value.Items);
        Assert.Equal(7m, result.Value.Items[0].AvailableQuantity);
        Assert.Equal(filter, store.LastFilter);
    }

    [Fact]
    public async Task ListAsync_WhenPageSizeExceedsMaximum_ReturnsInvalidWithoutQueryingStore()
    {
        var store = new FakeReadStore(
            new PagedResult<InventoryBalanceReportItem>(
                [],
                1,
                20,
                0));

        var service = new InventoryBalanceReportQueryService(store);

        var result = await service.ListAsync(
            new InventoryBalanceReportFilter(
                null,
                null,
                Page: 1,
                PageSize: 101));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Null(result.Value);
        Assert.Null(store.LastFilter);
    }

    private sealed class FakeReadStore(
        PagedResult<InventoryBalanceReportItem> result)
        : IInventoryBalanceReportReadStore
    {
        public InventoryBalanceReportFilter? LastFilter { get; private set; }

        public Task<PagedResult<InventoryBalanceReportItem>> ListAsync(
            InventoryBalanceReportFilter filter,
            CancellationToken cancellationToken)
        {
            LastFilter = filter;
            return Task.FromResult(result);
        }
    }
}
