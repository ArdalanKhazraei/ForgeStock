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