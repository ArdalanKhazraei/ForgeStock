namespace ForgeStock.Application.Inventory;

public sealed record TransferStockInput(
    Guid ProductId,
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    decimal Quantity,
    string Reference,
    Guid? OperationId = null);

public sealed record StockTransferOutput(
    Guid OperationId,
    Guid OutboundMovementId,
    Guid InboundMovementId,
    InventoryBalanceOutput SourceBalance,
    InventoryBalanceOutput DestinationBalance);
