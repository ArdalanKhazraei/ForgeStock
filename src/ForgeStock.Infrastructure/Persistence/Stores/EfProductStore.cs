using ForgeStock.Application.Common;
using ForgeStock.Application.Products;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfProductStore(ForgeStockDbContext db)
    : IProductStore
{
    public Task<bool> ExistsBySkuAsync(
        string sku,
        CancellationToken cancellationToken) =>
        db.Products.AnyAsync(
            product => product.Sku == sku,
            cancellationToken);

    public Task<Product?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        db.Products.FirstOrDefaultAsync(
            product => product.Id == id,
            cancellationToken);

    public async Task<PagedResult<Product>> ListAsync(
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            query = query.Where(product =>
                product.Sku.Contains(term)
                || product.Name.Contains(term));
        }

        if (isActive.HasValue)
        {
            query = query.Where(product =>
                product.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(product => product.Sku)
            .ThenBy(product => product.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Product>(
            items,
            page,
            pageSize,
            totalCount);
    }

    public async Task AddAsync(
        Product product,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await db.Products.AddAsync(product, cancellationToken);
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (IsSkuUniqueViolation(exception))
        {
            throw new PersistenceConflictException(
                "A product with that SKU already exists.",
                exception);
        }
    }

    private static bool IsSkuUniqueViolation(
        DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres
        && postgres.SqlState == PostgresErrorCodes.UniqueViolation
        && postgres.ConstraintName == "ux_products_sku";
}