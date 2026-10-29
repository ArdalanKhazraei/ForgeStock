using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed record CreateStockReservationInput(
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string Reference);

public sealed record StockReservationOutput(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string Reference,
    StockReservationStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? CreatedByActorId,
    string? CompletedByActorId)
{
    public static StockReservationOutput From(
        StockReservation reservation) =>
        new(
            reservation.Id,
            reservation.ProductId,
            reservation.WarehouseId,
            reservation.Quantity,
            reservation.Reference,
            reservation.Status,
            reservation.CreatedAtUtc,
            reservation.CompletedAtUtc,
            reservation.CreatedByActorId,
            reservation.CompletedByActorId);
}

public sealed record StockReservationOperationOutput(
    StockReservationOutput Reservation,
    InventoryBalanceOutput Balance,
    Guid? OperationId = null,
    Guid? MovementId = null);
