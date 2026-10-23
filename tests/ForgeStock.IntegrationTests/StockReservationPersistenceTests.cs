using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.IntegrationTests;

public sealed class StockReservationPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateAsync_PersistsReservationAndReservedBalanceAtomically()
    {
        var seed = await SeedAsync("RES-CREATE", reserveQuantity: null);
        await using (var operationDb = _database.CreateDbContext())
        {
            var service = new StockReservationService(
                new EfInventoryOperationStore(operationDb));

            var result = await service.CreateAsync(
                new CreateStockReservationInput(
                    seed.Product.Id, seed.Warehouse.Id, 4m, "RES-CREATE-REF"));

            Assert.Equal(UseCaseStatus.Success, result.Status);
            Assert.Equal(StockReservationStatus.Active, result.Value!.Reservation.Status);
            Assert.Equal(TimeSpan.Zero, result.Value.Reservation.CreatedAtUtc.Offset);
        }

        await using var verifyDb = _database.CreateDbContext();
        var persistedBalance = await verifyDb.InventoryBalances.AsNoTracking()
            .SingleAsync(x => x.ProductId == seed.Product.Id && x.WarehouseId == seed.Warehouse.Id);
        var persistedReservation = await verifyDb.StockReservations.AsNoTracking()
            .SingleAsync(x => x.Reference == "RES-CREATE-REF");

        Assert.Equal(10m, persistedBalance.OnHandQuantity);
        Assert.Equal(4m, persistedBalance.ReservedQuantity);
        Assert.Equal(6m, persistedBalance.AvailableQuantity);
        Assert.Equal(StockReservationStatus.Active, persistedReservation.Status);
        Assert.Empty(await verifyDb.StockMovements.ToListAsync());
    }

    [Fact]
    public async Task CancelAsync_PersistsCancelledStateAndReleasesReservedBalance()
    {
        var seed = await SeedAsync("RES-CANCEL", reserveQuantity: 4m);

        await using (var operationDb = _database.CreateDbContext())
        {
            var service = new StockReservationService(new EfInventoryOperationStore(operationDb));
            var result = await service.CancelAsync(seed.Reservation!.Id);
            Assert.Equal(UseCaseStatus.Success, result.Status);
            Assert.Equal(StockReservationStatus.Cancelled, result.Value!.Reservation.Status);
        }

        await using var verifyDb = _database.CreateDbContext();
        var balance = await verifyDb.InventoryBalances.AsNoTracking()
            .SingleAsync(x => x.ProductId == seed.Product.Id && x.WarehouseId == seed.Warehouse.Id);
        var reservation = await verifyDb.StockReservations.AsNoTracking()
            .SingleAsync(x => x.Id == seed.Reservation!.Id);

        Assert.Equal(10m, balance.OnHandQuantity);
        Assert.Equal(0m, balance.ReservedQuantity);
        Assert.Equal(StockReservationStatus.Cancelled, reservation.Status);
        Assert.NotNull(reservation.CompletedAtUtc);
        Assert.Equal(TimeSpan.Zero, reservation.CompletedAtUtc!.Value.Offset);
        Assert.Empty(await verifyDb.StockMovements.ToListAsync());
    }

    [Fact]
    public async Task FulfillAsync_PersistsBalanceReservationAndShipmentMovementTogether()
    {
        var seed = await SeedAsync("RES-FULFILL", reserveQuantity: 4m);
        Guid operationId;
        Guid movementId;

        await using (var operationDb = _database.CreateDbContext())
        {
            var service = new StockReservationService(new EfInventoryOperationStore(operationDb));
            var result = await service.FulfillAsync(seed.Reservation!.Id);
            Assert.Equal(UseCaseStatus.Success, result.Status);
            Assert.Equal(StockReservationStatus.Fulfilled, result.Value!.Reservation.Status);
            operationId = result.Value.OperationId!.Value;
            movementId = result.Value.MovementId!.Value;
        }

        await using var verifyDb = _database.CreateDbContext();
        var balance = await verifyDb.InventoryBalances.AsNoTracking()
            .SingleAsync(x => x.ProductId == seed.Product.Id && x.WarehouseId == seed.Warehouse.Id);
        var reservation = await verifyDb.StockReservations.AsNoTracking()
            .SingleAsync(x => x.Id == seed.Reservation!.Id);
        var movement = await verifyDb.StockMovements.AsNoTracking().SingleAsync();

        Assert.Equal(6m, balance.OnHandQuantity);
        Assert.Equal(0m, balance.ReservedQuantity);
        Assert.Equal(StockReservationStatus.Fulfilled, reservation.Status);
        Assert.NotNull(reservation.CompletedAtUtc);
        Assert.Equal(TimeSpan.Zero, reservation.CompletedAtUtc!.Value.Offset);
        Assert.Equal(movementId, movement.Id);
        Assert.Equal(operationId, movement.OperationId);
        Assert.Equal(seed.Product.Id, movement.ProductId);
        Assert.Equal(seed.Warehouse.Id, movement.WarehouseId);
        Assert.Equal(StockMovementType.Shipment, movement.Type);
        Assert.Equal(-4m, movement.QuantityDelta);
        Assert.Equal("RES-FULFILL-REF", movement.Reference);
        Assert.Equal(TimeSpan.Zero, movement.OccurredAtUtc.Offset);
    }

    [Fact]
    public async Task FulfillAsync_WhenMovementInsertFails_RollsBackReservationAndBalance()
    {
        var seed = await SeedAsync("RES-ROLLBACK", reserveQuantity: 4m);
        await CreateMovementRejectingTriggerAsync();

        try
        {
            await using var operationDb = _database.CreateDbContext();
            var service = new StockReservationService(new EfInventoryOperationStore(operationDb));

            await Assert.ThrowsAsync<DbUpdateException>(async () =>
            {
                await service.FulfillAsync(seed.Reservation!.Id);
            });
        }
        finally
        {
            await DropMovementRejectingTriggerAsync();
        }

        await using var verifyDb = _database.CreateDbContext();
        var balance = await verifyDb.InventoryBalances.AsNoTracking()
            .SingleAsync(x => x.ProductId == seed.Product.Id && x.WarehouseId == seed.Warehouse.Id);
        var reservation = await verifyDb.StockReservations.AsNoTracking()
            .SingleAsync(x => x.Id == seed.Reservation!.Id);

        Assert.Equal(10m, balance.OnHandQuantity);
        Assert.Equal(4m, balance.ReservedQuantity);
        Assert.Equal(6m, balance.AvailableQuantity);
        Assert.Equal(StockReservationStatus.Active, reservation.Status);
        Assert.Null(reservation.CompletedAtUtc);
        Assert.Empty(await verifyDb.StockMovements.ToListAsync());
    }

    private async Task<SeededReservation> SeedAsync(
        string skuPrefix,
        decimal? reserveQuantity)
    {
        var product = new Product($"{skuPrefix}-SKU", $"{skuPrefix} Product");
        var warehouse = new Warehouse($"{skuPrefix}-WH", $"{skuPrefix} Warehouse");
        var balance = new InventoryBalance(product.Id, warehouse.Id);
        balance.ReceiveStock(10m);

        StockReservation? reservation = null;
        if (reserveQuantity.HasValue)
        {
            balance.ReserveStock(reserveQuantity.Value);
            reservation = new StockReservation(
                product.Id, warehouse.Id, reserveQuantity.Value,
                skuPrefix == "RES-FULFILL" ? "RES-FULFILL-REF" :
                skuPrefix == "RES-ROLLBACK" ? "RES-ROLLBACK" : "RES-CANCEL-REF");
        }

        await using var seedDb = _database.CreateDbContext();
        seedDb.Products.Add(product);
        seedDb.Warehouses.Add(warehouse);
        seedDb.InventoryBalances.Add(balance);
        if (reservation is not null)
        {
            seedDb.StockReservations.Add(reservation);
        }
        await seedDb.SaveChangesAsync();

        return new SeededReservation(product, warehouse, reservation);
    }

    private async Task CreateMovementRejectingTriggerAsync()
    {
        await using var db = _database.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE OR REPLACE FUNCTION inventory.reject_test_reservation_movement()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                IF NEW."Reference" = 'RES-ROLLBACK' THEN
                    RAISE EXCEPTION 'forced reservation persistence failure';
                END IF;
                RETURN NEW;
            END;
            $$;

            CREATE TRIGGER trg_reject_test_reservation_movement
            BEFORE INSERT ON inventory.stock_movements
            FOR EACH ROW
            EXECUTE FUNCTION inventory.reject_test_reservation_movement();
            """);
    }

    private async Task DropMovementRejectingTriggerAsync()
    {
        await using var db = _database.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            DROP TRIGGER IF EXISTS trg_reject_test_reservation_movement
                ON inventory.stock_movements;
            DROP FUNCTION IF EXISTS inventory.reject_test_reservation_movement();
            """);
    }

    private sealed record SeededReservation(
        Product Product,
        Warehouse Warehouse,
        StockReservation? Reservation);
}
