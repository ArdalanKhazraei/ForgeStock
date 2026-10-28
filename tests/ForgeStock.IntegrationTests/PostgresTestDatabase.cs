
using ForgeStock.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ForgeStock.IntegrationTests;

internal sealed class PostgresTestDatabase
{
    private readonly string _connectionString;


    public PostgresTestDatabase()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "FORGESTOCK_TEST_CONNECTION_STRING");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set FORGESTOCK_TEST_CONNECTION_STRING to a " +
                "dedicated PostgreSQL test database.");
        }

        var builder = new NpgsqlConnectionStringBuilder(
            connectionString);

        if (!builder.Database.EndsWith(
                "_test",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration tests require a dedicated database " +
                "whose name ends with '_test'.");
        }

        _connectionString = connectionString;
    }


    public ForgeStockDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<ForgeStockDbContext>()
                .UseNpgsql(_connectionString)
                .Options;

        return new ForgeStockDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateDbContext();

        await db.Database.MigrateAsync();
    }

    public async Task ResetAsync()
    {
        await using var db = CreateDbContext();
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        // Delete dependent records before their principals.
        await db.StockMovements.ExecuteDeleteAsync();
        await db.StockReservations.ExecuteDeleteAsync();
        await db.StockOperationIdempotencyRecords.ExecuteDeleteAsync();
        await db.InventoryBalances.ExecuteDeleteAsync();
        await db.Products.ExecuteDeleteAsync();
        await db.Warehouses.ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }
}
