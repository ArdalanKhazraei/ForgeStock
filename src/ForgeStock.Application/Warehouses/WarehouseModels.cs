using ForgeStock.Domain.Entities;
using ForgeStock.Application.Common;

namespace ForgeStock.Application.Warehouses;

public sealed record CreateWarehouseInput(string Code, string Name);

public sealed record RenameWarehouseInput(string Name);

public sealed record WarehouseOutput(
    Guid Id,
    string Code,
    string Name,
    bool IsActive)
{
    public static WarehouseOutput From(Warehouse warehouse) =>
        new(
            warehouse.Id,
            warehouse.Code,
            warehouse.Name,
            warehouse.IsActive);
}

public interface IWarehouseStore
{
    Task<bool> ExistsByCodeAsync(
        string code,
        CancellationToken cancellationToken);

    Task<Warehouse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<PagedResult<Warehouse>> ListAsync(
        string? search,
        bool? isActive,
        int page,
        int pageSize,
        string sortBy,
        string sortDirection,
        CancellationToken cancellationToken);

    Task AddAsync(
        Warehouse warehouse,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
