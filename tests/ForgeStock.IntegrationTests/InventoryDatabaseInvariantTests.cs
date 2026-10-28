
using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryDatabaseInvariantTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    private Product _product = null!;
    private Warehouse _warehouse = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();

        _product = new Product(
            "DB-INVARIANT-001",
            "Database Invariant Test Product");

        _warehouse = new Warehouse(
            "DB-INVARIANT-WH",
            "Database Invariant Test Warehouse");

        await using var db = _database.CreateDbContext();

        db.Products.Add(_product);
        db.Warehouses.Add(_warehouse);

        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task InsertActiveReservationWithCompletionTimestamp_IsRejected()
    {
        await AssertInvalidReservationAsync(
            status: (int)StockReservationStatus.Active,
            completedAtUtc: DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task InsertCompletedReservationWithoutCompletionTimestamp_IsRejected()
    {
        await AssertInvalidReservationAsync(
            status: (int)StockReservationStatus.Fulfilled,
            completedAtUtc: null);
    }

    [Fact]
    public async Task InsertReservationWithUnknownStatus_IsRejected()
    {
        await AssertInvalidReservationAsync(
            status: 99,
            completedAtUtc: null);
    }

    [Fact]
    public async Task UpdateProductWithNegativeReorderLevel_IsRejected()
    {
        await using var db = _database.CreateDbContext();

        await AssertCheckViolationAsync(
            () => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE inventory.products
                SET "ReorderLevel" = {-1m}
                WHERE "Id" = {_product.Id}
                """),
            "ck_products_reorder_level_nonnegative");
    }

    [Fact]
    public async Task UpdateProductWithNegativeStandardUnitCost_IsRejected()
    {
        await using var db = _database.CreateDbContext();

        await AssertCheckViolationAsync(
            () => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE inventory.products
                SET "StandardUnitCost" = {-1m}
                WHERE "Id" = {_product.Id}
                """),
            "ck_products_standard_unit_cost_nonnegative");
    }

    [Fact]
    public async Task UpdateInventoryBalanceWithNegativeOnHandQuantity_IsRejected()
    {
        var balance = await CreateBalanceAsync(onHandQuantity: 10m);

        await using var db = _database.CreateDbContext();

        // A negative on-hand quantity necessarily also violates the
        // reserved <= on-hand constraint when reserved quantity is nonnegative.
        // Assert the PostgreSQL check violation without assuming which
        // of those two constraints PostgreSQL reports first.
        await AssertCheckViolationAsync(
            () => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE inventory.inventory_balances
                SET "OnHandQuantity" = {-1m}
                WHERE "Id" = {balance.Id}
                """),
            expectedConstraintName: null);
    }

    [Fact]
    public async Task UpdateInventoryBalanceWithNegativeReservedQuantity_IsRejected()
    {
        var balance = await CreateBalanceAsync(
            onHandQuantity: 10m,
            reservedQuantity: 2m);

        await using var db = _database.CreateDbContext();

        await AssertCheckViolationAsync(
            () => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE inventory.inventory_balances
                SET "ReservedQuantity" = {-1m}
                WHERE "Id" = {balance.Id}
                """),
            "ck_inventory_balances_reserved_nonnegative");
    }

    [Fact]
    public async Task UpdateInventoryBalanceWithReservedQuantityAboveOnHand_IsRejected()
    {
        var balance = await CreateBalanceAsync(
            onHandQuantity: 10m,
            reservedQuantity: 2m);

        await using var db = _database.CreateDbContext();

        await AssertCheckViolationAsync(
            () => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE inventory.inventory_balances
                SET "ReservedQuantity" = {11m}
                WHERE "Id" = {balance.Id}
                """),
            "ck_inventory_balances_reserved_lte_on_hand");
    }

    private async Task<InventoryBalance> CreateBalanceAsync(
        decimal onHandQuantity,
        decimal reservedQuantity = 0m)
    {
        var balance = new InventoryBalance(
            _product.Id,
            _warehouse.Id);

        if (onHandQuantity > 0m)
        {
            balance.ReceiveStock(onHandQuantity);
        }

        if (reservedQuantity > 0m)
        {
            balance.ReserveStock(reservedQuantity);
        }

        await using var db = _database.CreateDbContext();

        db.InventoryBalances.Add(balance);
        await db.SaveChangesAsync();

        return balance;
    }

    private static async Task AssertCheckViolationAsync(
        Func<Task<int>> operation,
        string? expectedConstraintName)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(
            operation);

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        if (expectedConstraintName is not null)
        {
            Assert.Equal(
                expectedConstraintName,
                exception.ConstraintName);
        }
    }

    private async Task AssertInvalidReservationAsync(
        int status,
        DateTimeOffset? completedAtUtc)
    {
        await using var db = _database.CreateDbContext();

        var reservationId = Guid.NewGuid();
        var createdAtUtc = DateTimeOffset.UtcNow;

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO inventory.stock_reservations
                    ("Id", "ProductId", "WarehouseId", "Quantity",
                     "Reference", "Status", "CreatedAtUtc", "CompletedAtUtc")
                VALUES
                    ({reservationId}, {_product.Id}, {_warehouse.Id}, {2m},
                     {"DB-INVARIANT-TEST"}, {status}, {createdAtUtc},
                     {completedAtUtc})
                """));

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        Assert.Equal(
            "ck_stock_reservations_lifecycle",
            exception.ConstraintName);
    }
}
