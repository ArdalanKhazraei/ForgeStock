using ForgeStock.Application.Common;
using ForgeStock.Application.Warehouses;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfWarehouseStore(ForgeStockDbContext db)
    : IWarehouseStore
{
    public Task<bool> ExistsByCodeAsync(
        string code,
        CancellationToken cancellationToken) =>
        db.Warehouses.AnyAsync(
            warehouse => warehouse.Code == code,
            cancellationToken);

    public Task<Warehouse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        db.Warehouses.FirstOrDefaultAsync(
            warehouse => warehouse.Id == id,
            cancellationToken);

    public async Task<IReadOnlyList<Warehouse>> ListAsync(
        CancellationToken cancellationToken) =>
        await db.Warehouses
            .AsNoTracking()
            .OrderBy(warehouse => warehouse.Code)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(
        Warehouse warehouse,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await db.Warehouses.AddAsync(warehouse, cancellationToken);
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (IsCodeUniqueViolation(exception))
        {
            throw new PersistenceConflictException(
                "A warehouse with that code already exists.",
                exception);
        }
    }

    private static bool IsCodeUniqueViolation(
        DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres
        && postgres.SqlState == PostgresErrorCodes.UniqueViolation
        && postgres.ConstraintName == "ux_warehouses_code";
}