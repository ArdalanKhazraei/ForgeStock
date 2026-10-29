using ForgeStock.Application.Warehouses;

namespace ForgeStock.Api.Warehouses;

public sealed record CreateWarehouseRequest(string Code, string Name);

public sealed record RenameWarehouseRequest(string Name);

public sealed record SetWarehouseActiveRequest(bool IsActive);

public sealed record WarehouseResponse(
    Guid Id,
    string Code,
    string Name,
    bool IsActive)
{
    public static WarehouseResponse From(WarehouseOutput warehouse) =>
        new(
            warehouse.Id,
            warehouse.Code,
            warehouse.Name,
            warehouse.IsActive);
}
