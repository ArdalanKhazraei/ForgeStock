
using ForgeStock.Domain.Common;

namespace ForgeStock.Domain.Entities;

public sealed class InventoryBalance
{
    public const int QuantityDecimalPlaces = 3;

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public decimal OnHandQuantity { get; private set; }

    public decimal ReservedQuantity { get; private set; }

    /// <summary>
    /// Application-managed optimistic concurrency token.
    /// A new token is assigned after every successful balance mutation.
    /// </summary>
    public Guid Version { get; private set; }

    public decimal AvailableQuantity => OnHandQuantity - ReservedQuantity;

    // EF Core can use this constructor when materializing an entity.
    private InventoryBalance()
    {
    }

    public InventoryBalance(Guid productId, Guid warehouseId)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("Product ID is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            throw new DomainException("Warehouse ID is required.");
        }

        Id = Guid.NewGuid();
        ProductId = productId;
        WarehouseId = warehouseId;
        OnHandQuantity = 0m;
        ReservedQuantity = 0m;
        Version = Guid.NewGuid();
    }

    public void ReceiveStock(decimal quantity)
    {
        ValidatePositiveQuantity(quantity);

        OnHandQuantity += quantity;
        AdvanceVersion();
    }

    public void ShipStock(decimal quantity)
    {
        ValidatePositiveQuantity(quantity);

        if (quantity > AvailableQuantity)
        {
            throw new DomainException(
                "Cannot ship more stock than the available quantity.");
        }

        OnHandQuantity -= quantity;
        AdvanceVersion();
    }

    public void ReserveStock(decimal quantity)
    {
        ValidatePositiveQuantity(quantity);

        if (quantity > AvailableQuantity)
        {
            throw new DomainException(
                "Cannot reserve more stock than the available quantity.");
        }

        ReservedQuantity += quantity;
        AdvanceVersion();
    }

    public void ReleaseReservation(decimal quantity)
    {
        ValidatePositiveQuantity(quantity);

        if (quantity > ReservedQuantity)
        {
            throw new DomainException(
                "Cannot release more stock than the reserved quantity.");
        }

        ReservedQuantity -= quantity;
        AdvanceVersion();
    }

    public void FulfillReservation(decimal quantity)
    {
        ValidatePositiveQuantity(quantity);

        if (quantity > ReservedQuantity)
        {
            throw new DomainException(
                "Cannot fulfill more stock than the reserved quantity.");
        }

        ReservedQuantity -= quantity;
        OnHandQuantity -= quantity;
        AdvanceVersion();
    }

    private void AdvanceVersion()
    {
        Version = Guid.NewGuid();
    }

    private static void ValidatePositiveQuantity(decimal quantity)
    {
        if (quantity <= 0m)
        {
            throw new DomainException(
                "Quantity must be greater than zero.");
        }

        var scale = (decimal)Math.Pow(10, QuantityDecimalPlaces);

        if (quantity * scale != decimal.Truncate(quantity * scale))
        {
            throw new DomainException(
                $"Quantity cannot have more than {QuantityDecimalPlaces} decimal places.");
        }
    }
}
