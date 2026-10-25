
using ForgeStock.Domain.Common;

namespace ForgeStock.Domain.Entities;

public sealed class StockReservation
{
    public const int MaxReferenceLength = 100;
    public const int QuantityDecimalPlaces = 3;
    public const int MaxActorIdLength = 200;

    public Guid Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public string? CreatedByActorId { get; private set; }

    public string? CompletedByActorId { get; private set; }

    public decimal Quantity { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public StockReservationStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    // EF Core can use this constructor when materializing an entity.
    private StockReservation()
    {
    }

    public StockReservation(
        Guid productId,
        Guid warehouseId,
        decimal quantity,
        string reference,
        string? createdByActorId = null)
    {
        if (productId == Guid.Empty)
        {
            throw new DomainException("Product ID is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            throw new DomainException("Warehouse ID is required.");
        }

        ValidateQuantity(quantity);

        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new DomainException("Reservation reference is required.");
        }

        var normalizedReference = reference.Trim();

        if (normalizedReference.Length > MaxReferenceLength)
        {
            throw new DomainException(
                $"Reservation reference cannot exceed {MaxReferenceLength} characters.");
        }

        var normalizedActorId = string.IsNullOrWhiteSpace(createdByActorId)
            ? null
            : createdByActorId.Trim();

        if (normalizedActorId?.Length > MaxActorIdLength)
        {
            throw new DomainException(
                $"Actor ID cannot exceed {MaxActorIdLength} characters.");
        }

        Id = Guid.NewGuid();
        ProductId = productId;
        WarehouseId = warehouseId;
        Quantity = quantity;
        Reference = normalizedReference;
        Status = StockReservationStatus.Active;
        CreatedAtUtc = DateTimeOffset.UtcNow;
        CreatedByActorId = normalizedActorId;
    }

    public void Fulfill(string? completedByActorId = null)
    {
        EnsureActive();

        CompletedByActorId = NormalizeActorId(completedByActorId);
        Status = StockReservationStatus.Fulfilled;
        CompletedAtUtc = DateTimeOffset.UtcNow;
    }

    public void Cancel(string? completedByActorId = null)
    {
        EnsureActive();

        CompletedByActorId = NormalizeActorId(completedByActorId);
        Status = StockReservationStatus.Cancelled;
        CompletedAtUtc = DateTimeOffset.UtcNow;
    }

    private void EnsureActive()
    {
        if (Status != StockReservationStatus.Active)
        {
            throw new DomainException(
                $"Cannot change a reservation with status '{Status}'.");
        }
    }

    private static void ValidateQuantity(decimal quantity)
    {
        if (quantity <= 0m)
        {
            throw new DomainException(
                "Reservation quantity must be greater than zero.");
        }

        if (quantity != decimal.Round(quantity, QuantityDecimalPlaces))
        {
            throw new DomainException(
                $"Reservation quantity cannot have more than {QuantityDecimalPlaces} decimal places.");
        }
    }

    private static string? NormalizeActorId(string? actorId)
    {
        var normalizedActorId = string.IsNullOrWhiteSpace(actorId)
            ? null
            : actorId.Trim();

        if (normalizedActorId?.Length > MaxActorIdLength)
        {
            throw new DomainException(
                $"Actor ID cannot exceed {MaxActorIdLength} characters.");
        }

        return normalizedActorId;
    }
}
