using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Tests;

public sealed class InventoryBalanceQueryServiceTests
{
    [Fact]
    public async Task GetAsync_WhenBalanceExists_ReturnsOnHandReservedAndAvailable()
    {
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var balance = new InventoryBalance(productId, warehouseId);
        balance.ReceiveStock(10m);
        balance.ReserveStock(3m);
        var store = new FakeReadStore(balance);
        var service = new InventoryBalanceQueryService(store);

        var result = await service.GetAsync(productId, warehouseId);

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal(productId, result.Value!.ProductId);
        Assert.Equal(warehouseId, result.Value.WarehouseId);
        Assert.Equal(10m, result.Value.OnHandQuantity);
        Assert.Equal(3m, result.Value.ReservedQuantity);
        Assert.Equal(7m, result.Value.AvailableQuantity);
        Assert.Equal(1, store.CallCount);
    }

    [Fact]
    public async Task GetAsync_WhenBalanceDoesNotExist_ReturnsNotFound()
    {
        var service = new InventoryBalanceQueryService(new FakeReadStore(null));

        var result = await service.GetAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task GetAsync_WhenProductIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var store = new FakeReadStore(null);
        var service = new InventoryBalanceQueryService(store);

        var result = await service.GetAsync(Guid.Empty, Guid.NewGuid());

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(0, store.CallCount);
    }

    [Fact]
    public async Task GetAsync_WhenWarehouseIdIsEmpty_ReturnsInvalidWithoutQueryingStore()
    {
        var store = new FakeReadStore(null);
        var service = new InventoryBalanceQueryService(store);

        var result = await service.GetAsync(Guid.NewGuid(), Guid.Empty);

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(0, store.CallCount);
    }

    private sealed class FakeReadStore(InventoryBalance? balance)
        : IInventoryBalanceReadStore
    {
        public int CallCount { get; private set; }

        public Task<InventoryBalance?> GetAsync(
            Guid productId,
            Guid warehouseId,
            CancellationToken cancellationToken)
        {
            CallCount++;
            var match = balance is not null
                && balance.ProductId == productId
                && balance.WarehouseId == warehouseId
                    ? balance
                    : null;
            return Task.FromResult(match);
        }
    }
}
