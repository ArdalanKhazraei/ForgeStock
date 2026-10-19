using ForgeStock.Domain.Entities;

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

    Task<IReadOnlyList<Warehouse>> ListAsync(
        CancellationToken cancellationToken);

    Task AddAsync(
        Warehouse warehouse,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}