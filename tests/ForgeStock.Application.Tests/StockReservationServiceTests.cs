using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Tests;

public sealed class StockReservationServiceTests
{
    [Fact]
    public async Task CreateAsync_ReservesAvailableStock()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                4m,
                "ORDER-100"));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal(StockReservationStatus.Active,
            result.Value!.Reservation.Status);
        Assert.Equal(10m, result.Value.Balance.OnHandQuantity);
        Assert.Equal(4m, result.Value.Balance.ReservedQuantity);
        Assert.Equal(6m, result.Value.Balance.AvailableQuantity);
        Assert.Single(setup.Store.Reservations);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task CreateAsync_WhenStockIsInsufficient_ReturnsInvalid()
    {
        var setup = new TestSetup();
        setup.AddStock(3m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                4m,
                "ORDER-100"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
        Assert.Empty(setup.Store.Reservations);
    }

    [Fact]
    public async Task CreateAsync_WithInvalidQuantity_ReturnsInvalid()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                0m,
                "ORDER-100"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Empty(setup.Store.Reservations);
    }

    [Fact]
    public async Task CancelAsync_ReleasesReservedStock()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var created = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                4m,
                "ORDER-100"));

        var cancelled = await service.CancelAsync(
            created.Value!.Reservation.Id);

        Assert.Equal(UseCaseStatus.Success, cancelled.Status);
        Assert.Equal(StockReservationStatus.Cancelled,
            cancelled.Value!.Reservation.Status);
        Assert.Equal(10m, cancelled.Value.Balance.OnHandQuantity);
        Assert.Equal(0m, cancelled.Value.Balance.ReservedQuantity);
        Assert.Equal(10m, cancelled.Value.Balance.AvailableQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task FulfillAsync_ReducesOnHandAndReservedStock()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var created = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                4m,
                "ORDER-100"));

        var fulfilled = await service.FulfillAsync(
            created.Value!.Reservation.Id);

        Assert.Equal(UseCaseStatus.Success, fulfilled.Status);
        Assert.Equal(StockReservationStatus.Fulfilled,
            fulfilled.Value!.Reservation.Status);
        Assert.Equal(6m, fulfilled.Value.Balance.OnHandQuantity);
        Assert.Equal(0m, fulfilled.Value.Balance.ReservedQuantity);
        Assert.Equal(6m, fulfilled.Value.Balance.AvailableQuantity);

        var movement = Assert.Single(setup.Store.Movements);
        Assert.Equal(StockMovementType.Shipment, movement.Type);
        Assert.Equal(-4m, movement.QuantityDelta);
        Assert.Equal("ORDER-100", movement.Reference);
        Assert.Equal(fulfilled.Value.OperationId, movement.OperationId);
        Assert.Equal(movement.Id, fulfilled.Value.MovementId);
    }

    [Fact]
    public async Task CancelAsync_CannotCancelReservationTwice()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var created = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                4m,
                "ORDER-100"));

        await service.CancelAsync(created.Value!.Reservation.Id);
        var repeated = await service.CancelAsync(
            created.Value.Reservation.Id);

        Assert.Equal(UseCaseStatus.Invalid, repeated.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
    }

    [Fact]
    public async Task FulfillAsync_WhenReservationMissing_ReturnsNotFound()
    {
        var setup = new TestSetup();
        var service = new StockReservationService(setup.Store);

        var result = await service.FulfillAsync(Guid.NewGuid());

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task CreateAsync_WithNegativeQuantity_ReturnsInvalid()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                -2m,
                "ORDER-NEGATIVE"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
        Assert.Empty(setup.Store.Reservations);
    }

    [Fact]
    public async Task CreateAsync_WithInactiveProduct_ReturnsInvalid()
    {
        var setup = new TestSetup();
        setup.Product.Deactivate();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                2m,
                "ORDER-INACTIVE-PRODUCT"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
        Assert.Empty(setup.Store.Reservations);
    }

    [Fact]
    public async Task CreateAsync_WithInactiveWarehouse_ReturnsInvalid()
    {
        var setup = new TestSetup();
        setup.Warehouse.Deactivate();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                setup.Warehouse.Id,
                2m,
                "ORDER-INACTIVE-WAREHOUSE"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
        Assert.Empty(setup.Store.Reservations);
    }

    [Fact]
    public async Task CreateAsync_WithMissingWarehouse_ReturnsNotFound()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CreateAsync(
            new CreateStockReservationInput(
                setup.Product.Id,
                Guid.NewGuid(),
                2m,
                "ORDER-MISSING-WAREHOUSE"));

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
        Assert.Empty(setup.Store.Reservations);
    }

    [Fact]
    public async Task CancelAsync_WhenReservationMissing_ReturnsNotFound()
    {
        var setup = new TestSetup();
        setup.AddStock(10m);
        var service = new StockReservationService(setup.Store);

        var result = await service.CancelAsync(Guid.NewGuid());

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
        Assert.Equal(0m, setup.Store.Balances[0].ReservedQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    private sealed class TestSetup
    {
        public FakeStore Store { get; } = new();
        public Product Product { get; } = new("SKU-1", "Widget");
        public Warehouse Warehouse { get; } = new("WH-1", "Main");

        public TestSetup()
        {
            Store.Products.Add(Product);
            Store.Warehouses.Add(Warehouse);
        }

        public void AddStock(decimal quantity)
        {
            var balance = new InventoryBalance(Product.Id, Warehouse.Id);
            balance.ReceiveStock(quantity);
            Store.Balances.Add(balance);
        }
    }

    private sealed class FakeStore : IInventoryOperationStore
    {
        public List<Product> Products { get; } = [];
        public List<Warehouse> Warehouses { get; } = [];
        public List<InventoryBalance> Balances { get; } = [];
        public List<StockReservation> Reservations { get; } = [];
        public List<StockMovement> Movements { get; } = [];

        public Task<T> ExecuteInTransactionAsync<T>(
            Func<IInventoryOperationSession, CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken) =>
            operation(new FakeSession(this), cancellationToken);

        private sealed class FakeSession(FakeStore store)
            : IInventoryOperationSession
        {
            public Task<Product?> GetProductAsync(
                Guid id, CancellationToken cancellationToken) =>
                Task.FromResult(store.Products.FirstOrDefault(p => p.Id == id));

            public Task<Warehouse?> GetWarehouseAsync(
                Guid id, CancellationToken cancellationToken) =>
                Task.FromResult(store.Warehouses.FirstOrDefault(w => w.Id == id));

            public Task<InventoryBalance?> GetBalanceAsync(
                Guid productId,
                Guid warehouseId,
                CancellationToken cancellationToken) =>
                Task.FromResult(store.Balances.FirstOrDefault(
                    b => b.ProductId == productId
                         && b.WarehouseId == warehouseId));

            public Task<StockReservation?> GetReservationAsync(
                Guid id, CancellationToken cancellationToken) =>
                Task.FromResult(
                    store.Reservations.FirstOrDefault(r => r.Id == id));

            public void AddBalance(InventoryBalance balance) =>
                store.Balances.Add(balance);

            public void AddReservation(StockReservation reservation) =>
                store.Reservations.Add(reservation);

            public void AddMovement(StockMovement movement) =>
                store.Movements.Add(movement);

            public Task SaveChangesAsync(CancellationToken cancellationToken) =>
                Task.CompletedTask;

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
