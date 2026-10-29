using ForgeStock.Domain.Entities;
using ForgeStock.Application.Common;

namespace ForgeStock.Application.Products;

public sealed record CreateProductInput(
    string Sku,
    string Name,
    decimal ReorderLevel = 0m,
    decimal StandardUnitCost = 0m);

public sealed record RenameProductInput(string Name);

public sealed record UpdateProductStockPolicyInput(
    decimal ReorderLevel,
    decimal StandardUnitCost);

public sealed record ProductOutput(
    Guid Id,
    string Sku,
    string Name,
    bool IsActive,
    decimal ReorderLevel = 0m,
    decimal StandardUnitCost = 0m)
{
    public static ProductOutput From(Product product) =>
        new(
            product.Id,
            product.Sku,
            product.Name,
            product.IsActive,
            product.ReorderLevel,
            product.StandardUnitCost);
}

public interface IProductStore
{
    Task<bool> ExistsBySkuAsync(
        string sku,
        CancellationToken cancellationToken);

    Task<Product?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<PagedResult<Product>> ListAsync(
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        string sortBy,
        string sortDirection,
        CancellationToken cancellationToken);

    Task AddAsync(
        Product product,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
