
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Xunit;

namespace ForgeStock.Application.Tests;

public sealed class StockTransferServiceTests
{
    [Fact]
    public async Task TransferAsync_TransfersStockAndCreatesPairedMovements()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m, destinationQuantity: 2m);

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 4m));

        Assert.True(result.IsSuccess);

        var output = result.Value;

        Assert.Equal(6m, output.SourceBalance.OnHandQuantity);
        Assert.Equal(6m, output.SourceBalance.AvailableQuantity);
        Assert.Equal(6m, output.DestinationBalance.OnHandQuantity);
        Assert.Equal(output.SourceBalance.ProductId, output.DestinationBalance.ProductId);
        Assert.Equal(setup.SourceWarehouse.Id, output.SourceBalance.WarehouseId);
        Assert.Equal(setup.DestinationWarehouse.Id, output.DestinationBalance.WarehouseId);

        Assert.Equal(2, setup.Store.Movements.Count);

        var outbound = setup.Store.Movements.Single(
            movement => movement.Id == output.OutboundMovementId);
        var inbound = setup.Store.Movements.Single(
            movement => movement.Id == output.InboundMovementId);

        Assert.Equal(StockMovementType.TransferOut, outbound.Type);
        Assert.Equal(StockMovementType.TransferIn, inbound.Type);

        Assert.Equal(-4m, outbound.QuantityDelta);
        Assert.Equal(4m, inbound.QuantityDelta);
        Assert.Equal(0m, outbound.QuantityDelta + inbound.QuantityDelta);

        Assert.Equal(output.OperationId, outbound.OperationId);
        Assert.Equal(output.OperationId, inbound.OperationId);

        Assert.Equal(setup.DestinationWarehouse.Id, outbound.RelatedWarehouseId);
        Assert.Equal(setup.SourceWarehouse.Id, inbound.RelatedWarehouseId);

        Assert.Equal("TRANSFER-001", outbound.Reference);
        Assert.Equal("TRANSFER-001", inbound.Reference);
    }

    [Fact]
    public async Task TransferAsync_CreatesDestinationBalanceWhenMissing()
    {
        var setup = TestSetup.Create(sourceQuantity: 8m);

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 3m));

        Assert.True(result.IsSuccess);
        Assert.Equal(5m, result.Value.SourceBalance.OnHandQuantity);
        Assert.Equal(3m, result.Value.DestinationBalance.OnHandQuantity);

        Assert.Contains(
            setup.Store.Balances,
            balance => balance.ProductId == setup.Product.Id
                && balance.WarehouseId == setup.DestinationWarehouse.Id);
    }

    [Fact]
    public async Task TransferAsync_RejectsTransferExceedingAvailableStock()
    {
        var setup = TestSetup.Create(sourceQuantity: 5m);

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 6m));

        Assert.False(result.IsSuccess);
        Assert.Equal(5m, setup.SourceBalance.OnHandQuantity);
        Assert.Equal(0m, setup.SourceBalance.ReservedQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_DoesNotTransferReservedStock()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);
        setup.SourceBalance.ReserveStock(4m);

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 7m));

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Equal(4m, setup.SourceBalance.ReservedQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task TransferAsync_RejectsNonPositiveQuantity(decimal quantity)
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: quantity));

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_RejectsSameSourceAndDestination()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);

        var input = setup.Input(quantity: 2m) with
        {
            DestinationWarehouseId = setup.SourceWarehouse.Id
        };

        var result = await setup.Service.TransferAsync(input);

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_RejectsInactiveProduct()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);
        setup.Product.Deactivate();

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 2m));

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_RejectsInactiveSourceWarehouse()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);
        setup.SourceWarehouse.Deactivate();

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 2m));

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_RejectsInactiveDestinationWarehouse()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);
        setup.DestinationWarehouse.Deactivate();

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 2m));

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_RejectsMissingProduct()
    {
        var setup = TestSetup.Create(sourceQuantity: 10m);

        var input = setup.Input(quantity: 2m) with
        {
            ProductId = Guid.NewGuid()
        };

        var result = await setup.Service.TransferAsync(input);

        Assert.False(result.IsSuccess);
        Assert.Equal(10m, setup.SourceBalance.OnHandQuantity);
        Assert.Empty(setup.Store.Movements);
    }

    [Fact]
    public async Task TransferAsync_RejectsMissingSourceBalance()
    {
        var setup = TestSetup.CreateWithoutSourceBalance();

        var result = await setup.Service.TransferAsync(
            setup.Input(quantity: 2m));

        Assert.False(result.IsSuccess);
        Assert.Empty(setup.Store.Movements);
        Assert.DoesNotContain(
            setup.Store.Balances,
            balance => balance.WarehouseId == setup.DestinationWarehouse.Id);
    }

    private sealed class TestSetup
    {
        public required FakeStore Store { get; init; }
        public required StockTransferService Service { get; init; }
        public required Product Product { get; init; }
        public required Warehouse SourceWarehouse { get; init; }
        public required Warehouse DestinationWarehouse { get; init; }
        public required InventoryBalance SourceBalance { get; init; }

        public TransferStockInput Input(decimal quantity) =>
            new(
                Product.Id,
                SourceWarehouse.Id,
                DestinationWarehouse.Id,
                quantity,
                "TRANSFER-001");

        public static TestSetup Create(
            decimal sourceQuantity,
            decimal destinationQuantity = 0m)
        {
            var setup = CreateWithoutSourceBalance();

            setup.Store.Balances.Add(setup.SourceBalance);

            setup.SourceBalance.ReceiveStock(sourceQuantity);

            if (destinationQuantity > 0m)
            {
                var destinationBalance = new InventoryBalance(
                    setup.Product.Id,
                    setup.DestinationWarehouse.Id);

                destinationBalance.ReceiveStock(destinationQuantity);
                setup.Store.Balances.Add(destinationBalance);
            }

            return setup;
        }

        public static TestSetup CreateWithoutSourceBalance()
        {
            var product = new Product("TEST-001", "Test product");
            var sourceWarehouse = new Warehouse("SOURCE", "Source warehouse");
            var destinationWarehouse = new Warehouse("DEST", "Destination warehouse");

            var sourceBalance = new InventoryBalance(
                product.Id,
                sourceWarehouse.Id);

            var store = new FakeStore();
            store.Products.Add(product);
            store.Warehouses.Add(sourceWarehouse);
            store.Warehouses.Add(destinationWarehouse);

            return new TestSetup
            {
                Store = store,
                Service = new StockTransferService(store),
                Product = product,
                SourceWarehouse = sourceWarehouse,
                DestinationWarehouse = destinationWarehouse,
                SourceBalance = sourceBalance
            };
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
            CancellationToken cancellationToken)
        {
            var session = new FakeSession(this);
            return operation(session, cancellationToken);
        }
    }

    private sealed class FakeSession(FakeStore store)
        : IInventoryOperationSession
    {
        public Task<Product?> GetProductAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(store.Products.FirstOrDefault(
                product => product.Id == id));

        public Task<Warehouse?> GetWarehouseAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(store.Warehouses.FirstOrDefault(
                warehouse => warehouse.Id == id));

        public Task<InventoryBalance?> GetBalanceAsync(
            Guid productId,
            Guid warehouseId,
            CancellationToken cancellationToken) =>
            Task.FromResult(store.Balances.FirstOrDefault(
                balance => balance.ProductId == productId
                    && balance.WarehouseId == warehouseId));

        public Task<StockReservation?> GetReservationAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(store.Reservations.FirstOrDefault(
                reservation => reservation.Id == id));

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
