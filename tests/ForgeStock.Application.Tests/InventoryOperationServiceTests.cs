using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Tests;

public sealed class InventoryOperationServiceTests
{
    [Fact]
    public async Task ReceiveAsync_IncreasesBalanceAndRecordsMovement()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        var warehouse = new Warehouse("WH-1", "Main");
        store.Products.Add(product);
        store.Warehouses.Add(warehouse);

        var service = new InventoryOperationService(store);

        var result = await service.ReceiveAsync(
            new ReceiveStockInput(
                product.Id, warehouse.Id, 12.500m, "PO-100"));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal(12.500m, result.Value!.Balance.OnHandQuantity);
        Assert.Equal(12.500m, result.Value.Balance.AvailableQuantity);
        Assert.Single(store.Movements);
        Assert.Equal(StockMovementType.Receipt, store.Movements[0].Type);
        Assert.Equal(12.500m, store.Movements[0].QuantityDelta);
        Assert.Equal(result.Value.OperationId, store.Movements[0].OperationId);
    }

    [Fact]
    public async Task ShipAsync_WithInsufficientAvailableStock_IsInvalid()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        var warehouse = new Warehouse("WH-1", "Main");
        store.Products.Add(product);
        store.Warehouses.Add(warehouse);

        var balance = new InventoryBalance(product.Id, warehouse.Id);
        balance.ReceiveStock(5m);
        balance.ReserveStock(4m);
        store.Balances.Add(balance);

        var service = new InventoryOperationService(store);

        var result = await service.ShipAsync(
            new ShipStockInput(
                product.Id, warehouse.Id, 2m, "SHIP-100"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(5m, balance.OnHandQuantity);
        Assert.Equal(4m, balance.ReservedQuantity);
        Assert.Empty(store.Movements);
    }

    [Fact]
    public async Task AdjustAsync_WithNegativeDelta_ReducesOnHandAndRecordsAdjustment()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        var warehouse = new Warehouse("WH-1", "Main");
        store.Products.Add(product);
        store.Warehouses.Add(warehouse);

        var balance = new InventoryBalance(product.Id, warehouse.Id);
        balance.ReceiveStock(10m);
        store.Balances.Add(balance);

        var service = new InventoryOperationService(store);

        var result = await service.AdjustAsync(
            new AdjustStockInput(
                product.Id, warehouse.Id, -2.250m, "COUNT-100"));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal(7.750m, result.Value!.Balance.OnHandQuantity);
        Assert.Equal(StockMovementType.Adjustment, store.Movements[0].Type);
        Assert.Equal(-2.250m, store.Movements[0].QuantityDelta);
    }

    [Fact]
    public async Task ReceiveAsync_WithMissingProduct_ReturnsNotFound()
    {
        var store = new FakeInventoryOperationStore();
        store.Warehouses.Add(new Warehouse("WH-1", "Main"));

        var service = new InventoryOperationService(store);

        var result = await service.ReceiveAsync(
            new ReceiveStockInput(
                Guid.NewGuid(), store.Warehouses[0].Id, 1m, "PO-100"));

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
        Assert.Empty(store.Balances);
        Assert.Empty(store.Movements);
    }

    [Fact]
    public async Task ReceiveAsync_WithInactiveProduct_IsInvalid()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        product.Deactivate();

        var warehouse = new Warehouse("WH-1", "Main");
        store.Products.Add(product);
        store.Warehouses.Add(warehouse);

        var service = new InventoryOperationService(store);

        var result = await service.ReceiveAsync(
            new ReceiveStockInput(
                product.Id, warehouse.Id, 1m, "PO-100"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Empty(store.Movements);
    }

    [Fact]
    public async Task ReceiveAsync_WithInvalidQuantity_IsInvalid()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        var warehouse = new Warehouse("WH-1", "Main");
        store.Products.Add(product);
        store.Warehouses.Add(warehouse);

        var service = new InventoryOperationService(store);

        var result = await service.ReceiveAsync(
            new ReceiveStockInput(
                product.Id, warehouse.Id, 0m, "PO-100"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Empty(store.Movements);
    }

    [Fact]
    public async Task ReceiveAsync_WithInactiveWarehouse_IsInvalid()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        var warehouse = new Warehouse("WH-1", "Main");
        warehouse.Deactivate();

        store.Products.Add(product);
        store.Warehouses.Add(warehouse);

        var service = new InventoryOperationService(store);

        var result = await service.ReceiveAsync(
            new ReceiveStockInput(
                product.Id,
                warehouse.Id,
                5m,
                "PO-INACTIVE-WAREHOUSE"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Empty(store.Balances);
        Assert.Empty(store.Movements);
    }

    [Fact]
    public async Task ReceiveAsync_WithMissingWarehouse_ReturnsNotFound()
    {
        var store = new FakeInventoryOperationStore();
        var product = new Product("SKU-1", "Widget");
        store.Products.Add(product);

        var service = new InventoryOperationService(store);

        var result = await service.ReceiveAsync(
            new ReceiveStockInput(
                product.Id,
                Guid.NewGuid(),
                5m,
                "PO-MISSING-WAREHOUSE"));

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
        Assert.Empty(store.Balances);
        Assert.Empty(store.Movements);
    }

    private sealed class FakeInventoryOperationStore
        : IInventoryOperationStore
    {
        public List<Product> Products { get; } = [];
        public List<Warehouse> Warehouses { get; } = [];
        public List<InventoryBalance> Balances { get; } = [];
        public List<StockMovement> Movements { get; } = [];

        public List<StockReservation> Reservations { get; } = [];

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<IInventoryOperationSession, CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken)
        {
            var session = new FakeSession(this);
            return await operation(session, cancellationToken);
        }

        private sealed class FakeSession(
            FakeInventoryOperationStore store)
            : IInventoryOperationSession
        {
            public Task<Product?> GetProductAsync(
                Guid id,
                CancellationToken cancellationToken) =>
                Task.FromResult(
                    store.Products.FirstOrDefault(p => p.Id == id));

            public Task<Warehouse?> GetWarehouseAsync(
                Guid id,
                CancellationToken cancellationToken) =>
                Task.FromResult(
                    store.Warehouses.FirstOrDefault(w => w.Id == id));

            public Task<InventoryBalance?> GetBalanceAsync(
                Guid productId,
                Guid warehouseId,
                CancellationToken cancellationToken) =>
                Task.FromResult(store.Balances.FirstOrDefault(
                    b => b.ProductId == productId
                         && b.WarehouseId == warehouseId));

            public void AddBalance(InventoryBalance balance) =>
                store.Balances.Add(balance);

            public void AddMovement(StockMovement movement) =>
                store.Movements.Add(movement);

            public Task SaveChangesAsync(
                CancellationToken cancellationToken) =>
                Task.CompletedTask;

            public Task<StockReservation?> GetReservationAsync(
                Guid id,
                CancellationToken cancellationToken) =>
                Task.FromResult(
                    store.Reservations.FirstOrDefault(r => r.Id == id));

            public void AddReservation(StockReservation reservation) =>
                store.Reservations.Add(reservation);

            public Task<InventoryOperationKey?> GetOperationKeyAsync(
                Guid operationId,
                CancellationToken cancellationToken)
            {
                return Task.FromResult<InventoryOperationKey?>(null);
            }

            public Task<StockMovement?> GetMovementByOperationIdAsync(
                Guid operationId,
                CancellationToken cancellationToken)
            {
                return Task.FromResult<StockMovement?>(null);
            }

            public void AddOperationKey(InventoryOperationKey key)
            {
                // No-op: this fake does not persist idempotency keys.
            }

            public Task<IReadOnlyList<StockMovement>> GetTransferMovementsAsync(
                Guid operationId,
                CancellationToken cancellationToken)
            {
                return Task.FromResult<IReadOnlyList<StockMovement>>([]);
            }
        }
    }
}
