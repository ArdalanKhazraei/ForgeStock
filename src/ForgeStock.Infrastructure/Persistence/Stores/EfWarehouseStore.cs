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

    public async Task<PagedResult<Warehouse>> ListAsync(
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        string sortBy,
        string sortDirection,
        CancellationToken cancellationToken)
    {
        var query = db.Warehouses.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(warehouse =>
                warehouse.Code.Contains(term)
                || warehouse.Name.Contains(term));
        }

        if (isActive.HasValue)
        {
            query = query.Where(warehouse =>
                warehouse.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        IOrderedQueryable<Warehouse> orderedQuery =
            (sortBy, sortDirection) switch
            {
                ("code", "asc") => query.OrderBy(warehouse => warehouse.Code),
                ("code", "desc") => query.OrderByDescending(warehouse => warehouse.Code),
                ("name", "asc") => query.OrderBy(warehouse => warehouse.Name),
                ("name", "desc") => query.OrderByDescending(warehouse => warehouse.Name),
                _ => query.OrderBy(warehouse => warehouse.Code)
            };

        var items = await orderedQuery
            .ThenBy(warehouse => warehouse.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Warehouse>(
            items,
            page,
            pageSize,
            totalCount);
    }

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
