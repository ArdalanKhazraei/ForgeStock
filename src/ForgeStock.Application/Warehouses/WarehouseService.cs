using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Warehouses;

public sealed class WarehouseService(IWarehouseStore store)
{
    public async Task<UseCaseResult<WarehouseOutput>> CreateAsync(
        CreateWarehouseInput input,
        CancellationToken cancellationToken = default)
    {
        Warehouse warehouse;

        try
        {
            warehouse = new Warehouse(input.Code, input.Name);
        }
        catch (DomainException exception)
        {
            return UseCaseResult<WarehouseOutput>.Invalid(
                exception.Message);
        }

        if (await store.ExistsByCodeAsync(
                warehouse.Code, cancellationToken))
        {
            return UseCaseResult<WarehouseOutput>.Conflict(
                $"A warehouse with code '{warehouse.Code}' already exists.");
        }

         try
        {
            await store.AddAsync(warehouse, cancellationToken);
            await store.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConflictException exception)
        {
            return UseCaseResult<WarehouseOutput>.Conflict(
                exception.Message);
        }

        return UseCaseResult<WarehouseOutput>.Success(
            WarehouseOutput.From(warehouse));
    }

    public async Task<UseCaseResult<WarehouseOutput>> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var warehouse = await store.GetByIdAsync(id, cancellationToken);

        return warehouse is null
            ? UseCaseResult<WarehouseOutput>.NotFound(
                $"Warehouse '{id}' was not found.")
            : UseCaseResult<WarehouseOutput>.Success(
                WarehouseOutput.From(warehouse));
    }

    public async Task<PagedResult<WarehouseOutput>> ListAsync(
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        string sortBy = "code",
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

        return new PagedResult<WarehouseOutput>(
            result.Items.Select(WarehouseOutput.From).ToArray(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    public async Task<UseCaseResult<WarehouseOutput>> RenameAsync(
        Guid id,
        RenameWarehouseInput input,
        CancellationToken cancellationToken = default)
    {
        var warehouse = await store.GetByIdAsync(id, cancellationToken);

        if (warehouse is null)
        {
            return UseCaseResult<WarehouseOutput>.NotFound(
                $"Warehouse '{id}' was not found.");
        }

        try
        {
            warehouse.Rename(input.Name);
        }
        catch (DomainException exception)
        {
            return UseCaseResult<WarehouseOutput>.Invalid(
                exception.Message);
        }

        await store.SaveChangesAsync(cancellationToken);

        return UseCaseResult<WarehouseOutput>.Success(
            WarehouseOutput.From(warehouse));
    }

    public async Task<UseCaseResult<WarehouseOutput>> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var warehouse = await store.GetByIdAsync(id, cancellationToken);

        if (warehouse is null)
        {
            return UseCaseResult<WarehouseOutput>.NotFound(
                $"Warehouse '{id}' was not found.");
        }

        if (isActive)
        {
            warehouse.Reactivate();
        }
        else
        {
            warehouse.Deactivate();
        }

        await store.SaveChangesAsync(cancellationToken);

        return UseCaseResult<WarehouseOutput>.Success(
            WarehouseOutput.From(warehouse));
    }
}