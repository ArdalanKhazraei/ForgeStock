using ForgeStock.Application.Products;

namespace ForgeStock.Api.Products;

public sealed record CreateProductRequest(string Sku, string Name);

public sealed record RenameProductRequest(string Name);

public sealed record SetProductActiveRequest(bool IsActive);

public sealed record ProductResponse(
    Guid Id,
    string Sku,
    string Name,
    bool IsActive)
{
    public static ProductResponse From(ProductOutput product) =>
        new(product.Id, product.Sku, product.Name, product.IsActive);
}