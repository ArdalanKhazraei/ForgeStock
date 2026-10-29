using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed class StockReservationService(
    IInventoryOperationStore store)
{
    public Task<UseCaseResult<StockReservationOperationOutput>> CreateAsync(
        CreateStockReservationInput input,
        CancellationToken cancellationToken = default,
        string? actorId = null) =>
        ExecuteAsync(
            async (session, token) =>
            {
                var product = await session.GetProductAsync(
                    input.ProductId, token);

                if (product is null)
                {
                    return NotFound(
                        $"Product '{input.ProductId}' was not found.");
                }

                if (!product.IsActive)
                {
                    return Invalid(
                        "Reservations require an active product.");
                }

                var warehouse = await session.GetWarehouseAsync(
                    input.WarehouseId, token);

                if (warehouse is null)
                {
                    return NotFound(
                        $"Warehouse '{input.WarehouseId}' was not found.");
                }

                if (!warehouse.IsActive)
                {
                    return Invalid(
                        "Reservations require an active warehouse.");
                }

                var balance = await session.GetBalanceAsync(
                    input.ProductId, input.WarehouseId, token);

                if (balance is null)
                {
                    return Invalid(
                        "There is no stock available to reserve.");
                }

                balance.ReserveStock(input.Quantity);

                var reservation = new StockReservation(
                    input.ProductId,
                    input.WarehouseId,
                    input.Quantity,
                    input.Reference,
                    actorId);

                session.AddReservation(reservation);
                await session.SaveChangesAsync(token);

                return UseCaseResult<StockReservationOperationOutput>.Success(
                    new StockReservationOperationOutput(
                        StockReservationOutput.From(reservation),
                        ToBalanceOutput(balance)));
            },
            cancellationToken);

    public Task<UseCaseResult<StockReservationOperationOutput>> CancelAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default,
        string? actorId = null) =>
        ExecuteAsync(
            async (session, token) =>
            {
                var reservation = await session.GetReservationAsync(
                    reservationId, token);

                if (reservation is null)
                {
                    return NotFound(
                        $"Reservation '{reservationId}' was not found.");
                }

                var balance = await session.GetBalanceAsync(
                    reservation.ProductId,
                    reservation.WarehouseId,
                    token);

                if (balance is null)
                {
                    throw new InvalidOperationException(
                        "A reservation exists without its inventory balance.");
                }

                balance.ReleaseReservation(reservation.Quantity);
                reservation.Cancel(actorId);

                await session.SaveChangesAsync(token);

                return UseCaseResult<StockReservationOperationOutput>.Success(
                    new StockReservationOperationOutput(
                        StockReservationOutput.From(reservation),
                        ToBalanceOutput(balance)));
            },
            cancellationToken);

    public Task<UseCaseResult<StockReservationOperationOutput>> FulfillAsync(
        Guid reservationId,
        CancellationToken cancellationToken = default,
        string? actorId = null) =>
        ExecuteAsync(
            async (session, token) =>
            {
                var reservation = await session.GetReservationAsync(
                    reservationId, token);

                if (reservation is null)
                {
                    return NotFound(
                        $"Reservation '{reservationId}' was not found.");
                }

                var balance = await session.GetBalanceAsync(
                    reservation.ProductId,
                    reservation.WarehouseId,
                    token);

                if (balance is null)
                {
                    throw new InvalidOperationException(
                        "A reservation exists without its inventory balance.");
                }

                balance.FulfillReservation(reservation.Quantity);
                reservation.Fulfill(actorId);

                var operationId = Guid.NewGuid();
                var movement = new StockMovement(
                    reservation.ProductId,
                    reservation.WarehouseId,
                    StockMovementType.Shipment,
                    -reservation.Quantity,
                    reservation.Reference,
                    operationId,
                    actorId: actorId);

                session.AddMovement(movement);
                await session.SaveChangesAsync(token);

                return UseCaseResult<StockReservationOperationOutput>.Success(
                    new StockReservationOperationOutput(
                        StockReservationOutput.From(reservation),
                        ToBalanceOutput(balance),
                        operationId,
                        movement.Id));
            },
            cancellationToken);

    private async Task<UseCaseResult<StockReservationOperationOutput>>
        ExecuteAsync(
            Func<
                IInventoryOperationSession,
                CancellationToken,
                Task<UseCaseResult<StockReservationOperationOutput>>> operation,
            CancellationToken cancellationToken)
    {
        try
        {
            return await store.ExecuteInTransactionAsync(
                operation, cancellationToken);
        }
        catch (DomainException exception)
        {
            return Invalid(exception.Message);
        }
    }

    private static UseCaseResult<StockReservationOperationOutput> NotFound(
        string message) =>
        UseCaseResult<StockReservationOperationOutput>.NotFound(message);

    private static UseCaseResult<StockReservationOperationOutput> Invalid(
        string message) =>
        UseCaseResult<StockReservationOperationOutput>.Invalid(message);

    private static InventoryBalanceOutput ToBalanceOutput(
        InventoryBalance balance) =>
        new(
            balance.ProductId,
            balance.WarehouseId,
            balance.OnHandQuantity,
            balance.ReservedQuantity,
            balance.AvailableQuantity);
}
