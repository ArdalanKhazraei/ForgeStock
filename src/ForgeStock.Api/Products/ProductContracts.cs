using ForgeStock.Application.Products;

namespace ForgeStock.Api.Products;

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    decimal ReorderLevel = 0m,
    decimal StandardUnitCost = 0m);

public sealed record RenameProductRequest(string Name);

public sealed record SetProductActiveRequest(bool IsActive);

public sealed record UpdateProductStockPolicyRequest(
    decimal ReorderLevel,
    decimal StandardUnitCost);

public sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Name,
    bool IsActive,
    decimal ReorderLevel,
    decimal StandardUnitCost)
{
    public static ProductResponse From(ProductOutput product) =>
        new(
            product.Id,
            product.Sku,
            product.Name,
            product.IsActive,
            product.ReorderLevel,
            product.StandardUnitCost);
}
