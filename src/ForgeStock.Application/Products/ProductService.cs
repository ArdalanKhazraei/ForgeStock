using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Products;

public sealed class ProductService(IProductStore store)
{
    public async Task<UseCaseResult<ProductOutput>> CreateAsync(
        CreateProductInput input,
        CancellationToken cancellationToken = default)
    {
        Product product;

        try
        {
            product = new Product(
                input.Sku,
                input.Name,
                input.ReorderLevel,
                input.StandardUnitCost);
        }
        catch (DomainException exception)
        {
            return UseCaseResult<ProductOutput>.Invalid(
                exception.Message);
        }

        if (await store.ExistsBySkuAsync(
                product.Sku, cancellationToken))
        {
            return UseCaseResult<ProductOutput>.Conflict(
                $"A product with SKU '{product.Sku}' already exists.");
        }

        try
        {
            await store.AddAsync(product, cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException exception)
        {
            return UseCaseResult<ProductOutput>.Conflict(
                exception.Message);
        }

        return UseCaseResult<ProductOutput>.Success(
            ProductOutput.From(product));
    }

    public async Task<UseCaseResult<ProductOutput>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var product = await store.GetByIdAsync(id, cancellationToken);

        return product is null
            ? UseCaseResult<ProductOutput>.NotFound(
                $"Product '{id}' was not found.")
            : UseCaseResult<ProductOutput>.Success(
                ProductOutput.From(product));
    }

    public async Task<PagedResult<ProductOutput>> ListAsync(
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        string sortBy = "sku",
        string sortDirection = "asc",
        CancellationToken cancellationToken = default)
    {
        var result = await store.ListAsync(
            search,
            isActive,
            page,
            pageSize,
            sortBy,
            sortDirection,
            cancellationToken);

        return new PagedResult<ProductOutput>(
            result.Items.Select(ProductOutput.From).ToArray(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    public async Task<UseCaseResult<ProductOutput>> RenameAsync(
        Guid id,
        RenameProductInput input,
        CancellationToken cancellationToken = default)
    {
        var product = await store.GetByIdAsync(id, cancellationToken);

        if (product is null)
        {
            return UseCaseResult<ProductOutput>.NotFound(
                $"Product '{id}' was not found.");
        }

        try
        {
            product.Rename(input.Name);
        }
        catch (DomainException exception)
        {
            return UseCaseResult<ProductOutput>.Invalid(
                exception.Message);
        }

        await store.SaveChangesAsync(cancellationToken);

        return UseCaseResult<ProductOutput>.Success(
            ProductOutput.From(product));
    }

    public async Task<UseCaseResult<ProductOutput>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var product = await store.GetByIdAsync(id, cancellationToken);

        if (product is null)
        {
            return UseCaseResult<ProductOutput>.NotFound(
                $"Product '{id}' was not found.");
        }

        if (isActive)
        {
            product.Reactivate();
        }
        else
        {
            product.Deactivate();
        }

        await store.SaveChangesAsync(cancellationToken);

        return UseCaseResult<ProductOutput>.Success(
            ProductOutput.From(product));
    }

    public async Task<UseCaseResult<ProductOutput>> UpdateStockPolicyAsync(
        Guid id,
        UpdateProductStockPolicyInput input,
        CancellationToken cancellationToken = default)
    {
        var product = await store.GetByIdAsync(id, cancellationToken);

        if (product is null)
        {
            return UseCaseResult<ProductOutput>.NotFound(
                $"Product '{id}' was not found.");
        }

        try
        {
            product.UpdateStockPolicy(
                input.ReorderLevel,
                input.StandardUnitCost);
        }
        catch (DomainException exception)
        {
            return UseCaseResult<ProductOutput>.Invalid(exception.Message);
        }

        try
        {
            await store.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException exception)
        {
            return UseCaseResult<ProductOutput>.Conflict(exception.Message);
        }

        return UseCaseResult<ProductOutput>.Success(
            ProductOutput.From(product));
    }
}
