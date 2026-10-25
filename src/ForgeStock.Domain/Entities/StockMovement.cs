
using ForgeStock.Domain.Common;

namespace ForgeStock.Domain.Entities;

public sealed class StockMovement
{
    public const int MaxReferenceLength = 100;
    public const int QuantityDecimalPlaces = 3;
    public const int MaxActorIdLength = 200;

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public string? ActorId { get; private set; }

    public StockMovementType Type { get; private set; }

    // Positive means stock entered the warehouse.
    // Negative means stock left the warehouse.
    public decimal QuantityDelta { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    // Shared by records created as part of the same business operation.
    public Guid OperationId { get; private set; }

    // Populated for transfer movements.
    public Guid? RelatedWarehouseId { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    // EF Core can use this constructor when materializing an entity.
    private StockMovement()
    {
    }

    public StockMovement(
        Guid productId,
        Guid warehouseId,
        StockMovementType type,
        decimal quantityDelta,
        string reference,
        Guid operationId,
        Guid? relatedWarehouseId = null,
        string? actorId = null)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("Product ID is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            throw new DomainException("Warehouse ID is required.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new DomainException("Stock movement type is invalid.");
        }

        ValidateQuantityDelta(quantityDelta);
        ValidateTypeAndSign(type, quantityDelta);
        ValidateRelatedWarehouse(
            type,
            warehouseId,
            relatedWarehouseId);

        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new DomainException(
                "Stock movement reference is required.");
        }

        var normalizedReference = reference.Trim();

        if (normalizedReference.Length > MaxReferenceLength)
        {
            throw new DomainException(
                $"Stock movement reference cannot exceed {MaxReferenceLength} characters.");
        }

        if (operationId == Guid.Empty)
        {
            throw new DomainException("Operation ID is required.");
        }

        var normalizedActorId = string.IsNullOrWhiteSpace(actorId)
            ? null
            : actorId.Trim();

        if (normalizedActorId?.Length > MaxActorIdLength)
        {
            throw new DomainException(
                $"Actor ID cannot exceed {MaxActorIdLength} characters.");
        }

        Id = Guid.NewGuid();
        ProductId = productId;
        WarehouseId = warehouseId;
        Type = type;
        QuantityDelta = quantityDelta;
        Reference = normalizedReference;
        OperationId = operationId;
        RelatedWarehouseId = relatedWarehouseId;
        OccurredAtUtc = DateTimeOffset.UtcNow;
        ActorId = normalizedActorId;
    }

    private static void ValidateQuantityDelta(decimal quantityDelta)
    {
        if (quantityDelta == 0m)
        {
            throw new DomainException(
                "Stock movement quantity delta cannot be zero.");
        }

        if (quantityDelta != decimal.Round(
                quantityDelta,
                QuantityDecimalPlaces))
        {
            throw new DomainException(
                $"Stock movement quantity cannot have more than {QuantityDecimalPlaces} decimal places.");
        }
    }

    private static void ValidateTypeAndSign(
        StockMovementType type,
        decimal quantityDelta)
    {
        var validSign = type switch
        {
            StockMovementType.Receipt => quantityDelta > 0m,
            StockMovementType.Shipment => quantityDelta < 0m,
            StockMovementType.TransferIn => quantityDelta > 0m,
            StockMovementType.TransferOut => quantityDelta < 0m,

            // Adjustments may add or remove stock.
            StockMovementType.Adjustment => true,

            _ => false
        };

        if (!validSign)
        {
            throw new DomainException(
                $"Quantity delta has an invalid sign for movement type '{type}'.");
        }
    }

    private static void ValidateRelatedWarehouse(
        StockMovementType type,
        Guid warehouseId,
        Guid? relatedWarehouseId)
    {
        var isTransfer =
            type is StockMovementType.TransferIn
                or StockMovementType.TransferOut;

        if (!isTransfer && relatedWarehouseId.HasValue)
        {
            throw new DomainException(
                "Only transfer movements can specify a related warehouse.");
        }

        if (isTransfer && !relatedWarehouseId.HasValue)
        {
            throw new DomainException(
                "Transfer movements require a related warehouse.");
        }

        if (relatedWarehouseId == Guid.Empty)
        {
            throw new DomainException(
                "Related warehouse ID cannot be empty.");
        }

        if (relatedWarehouseId == warehouseId)
        {
            throw new DomainException(
                "A transfer must involve two different warehouses.");
        }
    }
}
