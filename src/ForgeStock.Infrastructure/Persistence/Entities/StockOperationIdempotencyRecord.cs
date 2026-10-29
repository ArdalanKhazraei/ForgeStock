using ForgeStock.Domain.Entities;

namespace ForgeStock.Infrastructure.Persistence.Entities;

public sealed class StockOperationIdempotencyRecord
{
    public Guid OperationId { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public Guid? RelatedWarehouseId { get; private set; }

    public StockMovementType Type { get; private set; }

    public decimal QuantityDelta { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    private StockOperationIdempotencyRecord()
    {
    }

    public StockOperationIdempotencyRecord(
        Guid operationId,
        Guid productId,
        Guid warehouseId,
        Guid? relatedWarehouseId,
        StockMovementType type,
        decimal quantityDelta,
        string reference)
    {
        OperationId = operationId;
        ProductId = productId;
        WarehouseId = warehouseId;
        RelatedWarehouseId = relatedWarehouseId;
        Type = type;
        QuantityDelta = quantityDelta;
        Reference = reference;
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }
}
