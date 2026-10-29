
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed record ReceiveStockInput(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string Reference,
    Guid? OperationId = null);

public sealed record ShipStockInput(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string Reference,
    Guid? OperationId = null);

public sealed record AdjustStockInput(
    Guid ProductId,
    Guid WarehouseId,
    decimal QuantityDelta,
    string Reference,
    Guid? OperationId = null);

public sealed record InventoryOperationKey(
    Guid OperationId,
    Guid ProductId,
    Guid WarehouseId,
    StockMovementType Type,
    decimal QuantityDelta,
    string Reference,
    Guid? RelatedWarehouseId = null);

public sealed record InventoryBalanceOutput(
    Guid ProductId,
    Guid WarehouseId,
    decimal OnHandQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity);

public sealed record InventoryOperationOutput(
    Guid OperationId,
    Guid MovementId,
    InventoryBalanceOutput Balance)
{
    public static InventoryOperationOutput Create(
        Guid operationId,
        StockMovement movement,
        InventoryBalance balance) =>
        new(
            operationId,
            movement.Id,
            new InventoryBalanceOutput(
                balance.ProductId,
                balance.WarehouseId,
                balance.OnHandQuantity,
                balance.ReservedQuantity,
                balance.AvailableQuantity));
}
