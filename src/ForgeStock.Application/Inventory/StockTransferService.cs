
using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed class StockTransferService(IInventoryOperationStore store)
{
    public async Task<UseCaseResult<StockTransferOutput>> TransferAsync(
        TransferStockInput input,
        CancellationToken cancellationToken = default,
        string? actorId = null)
    {
        var reference = input.Reference?.Trim() ?? string.Empty;

        if (input.OperationId == Guid.Empty)
        {
            return Invalid("Operation ID cannot be empty.");
        }

        if (input.SourceWarehouseId == input.DestinationWarehouseId)
        {
            return Invalid(
                "Source and destination warehouses must be different.");
        }

        var operationId = input.OperationId ?? Guid.NewGuid();

        try
        {
            return await ExecuteTransferAsync(
                input,
                operationId,
                reference,
                actorId,
                cancellationToken);
        }
        catch (InventoryIdempotencyException)
        {
            if (!input.OperationId.HasValue)
            {
                return Conflict(
                    "The transfer operation ID has already been claimed.");
            }

            return await ReplayAsync(
                input,
                operationId,
                reference,
                cancellationToken);
        }
        catch (InventoryConcurrencyException exception)
        {
            if (input.OperationId.HasValue)
            {
                var replay = await TryReplayAsync(
                    input,
                    operationId,
                    reference,
                    cancellationToken);

                if (replay is not null)
                {
                    return replay;
                }
            }

            return Conflict(exception.Message);
        }
        catch (DomainException exception)
        {
            return Invalid(exception.Message);
        }
    }

    private Task<UseCaseResult<StockTransferOutput>> ExecuteTransferAsync(
        TransferStockInput input,
        Guid operationId,
        string reference,
        string? actorId,
        CancellationToken cancellationToken) =>
        store.ExecuteInTransactionAsync(
            async (session, token) =>
            {
                if (input.OperationId.HasValue)
                {
                    var existingKey =
                        await session.GetOperationKeyAsync(
                            operationId,
                            token);

                    if (existingKey is not null)
                    {
                        return await ResolveExistingAsync(
                            session,
                            existingKey,
                            input,
                            operationId,
                            reference,
                            token);
                    }
                }

                var product = await session.GetProductAsync(
                    input.ProductId,
                    token);

                if (product is null)
                {
                    return NotFound(
                        $"Product '{input.ProductId}' was not found.");
                }

                if (!product.IsActive)
                {
                    return Invalid("Transfers require an active product.");
                }

                var sourceWarehouse = await session.GetWarehouseAsync(
                    input.SourceWarehouseId,
                    token);

                if (sourceWarehouse is null)
                {
                    return NotFound(
                        $"Source warehouse '{input.SourceWarehouseId}' was not found.");
                }

                if (!sourceWarehouse.IsActive)
                {
                    return Invalid("The source warehouse is inactive.");
                }

                var destinationWarehouse = await session.GetWarehouseAsync(
                    input.DestinationWarehouseId,
                    token);

                if (destinationWarehouse is null)
                {
                    return NotFound(
                        $"Destination warehouse '{input.DestinationWarehouseId}' was not found.");
                }

                if (!destinationWarehouse.IsActive)
                {
                    return Invalid("The destination warehouse is inactive.");
                }

                var sourceBalance = await session.GetBalanceAsync(
                    input.ProductId,
                    input.SourceWarehouseId,
                    token);

                if (sourceBalance is null)
                {
                    return Invalid(
                        "The source warehouse has no inventory available to transfer.");
                }

                var destinationBalance = await session.GetBalanceAsync(
                    input.ProductId,
                    input.DestinationWarehouseId,
                    token);

                if (destinationBalance is null)
                {
                    destinationBalance = new InventoryBalance(
                        input.ProductId,
                        input.DestinationWarehouseId);

                    session.AddBalance(destinationBalance);
                }

                // Claim the caller-provided key in the same transaction
                // as the stock mutations. A failed transfer rolls it back.
                if (input.OperationId.HasValue)
                {
                    session.AddOperationKey(
                        new InventoryOperationKey(
                            operationId,
                            input.ProductId,
                            input.SourceWarehouseId,
                            StockMovementType.TransferOut,
                            -input.Quantity,
                            reference,
                            input.DestinationWarehouseId));

                    await session.SaveChangesAsync(token);
                }

                // ShipStock enforces available-stock and reservation rules.
                sourceBalance.ShipStock(input.Quantity);
                destinationBalance.ReceiveStock(input.Quantity);

                var outboundMovement = new StockMovement(
                    input.ProductId,
                    input.SourceWarehouseId,
                    StockMovementType.TransferOut,
                    -input.Quantity,
                    reference,
                    operationId,
                    input.DestinationWarehouseId,
                    actorId);

                var inboundMovement = new StockMovement(
                    input.ProductId,
                    input.DestinationWarehouseId,
                    StockMovementType.TransferIn,
                    input.Quantity,
                    reference,
                    operationId,
                    input.SourceWarehouseId,
                    actorId);

                session.AddMovement(outboundMovement);
                session.AddMovement(inboundMovement);

                await session.SaveChangesAsync(token);

                return UseCaseResult<StockTransferOutput>.Success(
                    CreateOutput(
                        operationId,
                        outboundMovement,
                        inboundMovement,
                        sourceBalance,
                        destinationBalance));
            },
            cancellationToken);

    private Task<UseCaseResult<StockTransferOutput>> ReplayAsync(
        TransferStockInput input,
        Guid operationId,
        string reference,
        CancellationToken cancellationToken) =>
        store.ExecuteInTransactionAsync(
            async (session, token) =>
            {
                var key = await session.GetOperationKeyAsync(
                    operationId,
                    token);

                if (key is null)
                {
                    return Conflict(
                        "The transfer operation key could not be found.");
                }

                return await ResolveExistingAsync(
                    session,
                    key,
                    input,
                    operationId,
                    reference,
                    token);
            },
            cancellationToken);

    private async Task<UseCaseResult<StockTransferOutput>?> TryReplayAsync(
        TransferStockInput input,
        Guid operationId,
        string reference,
        CancellationToken cancellationToken) =>
        await store.ExecuteInTransactionAsync(
            async (session, token) =>
            {
                var key = await session.GetOperationKeyAsync(
                    operationId,
                    token);

                if (key is null)
                {
                    return null;
                }

                return await ResolveExistingAsync(
                    session,
                    key,
                    input,
                    operationId,
                    reference,
                    token);
            },
            cancellationToken);

    private static async Task<UseCaseResult<StockTransferOutput>>
        ResolveExistingAsync(
            IInventoryOperationSession session,
            InventoryOperationKey key,
            TransferStockInput input,
            Guid operationId,
            string reference,
            CancellationToken cancellationToken)
    {
        var matches =
            key.OperationId == operationId
            && key.ProductId == input.ProductId
            && key.WarehouseId == input.SourceWarehouseId
            && key.RelatedWarehouseId == input.DestinationWarehouseId
            && key.Type == StockMovementType.TransferOut
            && key.QuantityDelta == -input.Quantity
            && key.Reference == reference;

        if (!matches)
        {
            return Conflict(
                "This operation ID has already been used for a different request.");
        }

        var movements = await session.GetTransferMovementsAsync(
            operationId,
            cancellationToken);

        var outbound = movements
            .Where(movement =>
                movement.Type == StockMovementType.TransferOut)
            .ToArray();

        var inbound = movements
            .Where(movement =>
                movement.Type == StockMovementType.TransferIn)
            .ToArray();

        if (outbound.Length != 1 || inbound.Length != 1)
        {
            return Conflict(
                "The transfer operation does not have exactly one inbound "
                + "and one outbound movement.");
        }

        var sourceBalance = await session.GetBalanceAsync(
            input.ProductId,
            input.SourceWarehouseId,
            cancellationToken);

        var destinationBalance = await session.GetBalanceAsync(
            input.ProductId,
            input.DestinationWarehouseId,
            cancellationToken);

        if (sourceBalance is null || destinationBalance is null)
        {
            return Conflict(
                "The transfer exists, but one or both inventory balances "
                + "could not be found.");
        }

        return UseCaseResult<StockTransferOutput>.Success(
            CreateOutput(
                operationId,
                outbound[0],
                inbound[0],
                sourceBalance,
                destinationBalance));
    }

    private static StockTransferOutput CreateOutput(
        Guid operationId,
        StockMovement outbound,
        StockMovement inbound,
        InventoryBalance source,
        InventoryBalance destination) =>
        new(
            operationId,
            outbound.Id,
            inbound.Id,
            ToOutput(source),
            ToOutput(destination));

    private static InventoryBalanceOutput ToOutput(
        InventoryBalance balance) =>
        new(
            balance.ProductId,
            balance.WarehouseId,
            balance.OnHandQuantity,
            balance.ReservedQuantity,
            balance.AvailableQuantity);

    private static UseCaseResult<StockTransferOutput> NotFound(
        string message) =>
        UseCaseResult<StockTransferOutput>.NotFound(message);

    private static UseCaseResult<StockTransferOutput> Invalid(
        string message) =>
        UseCaseResult<StockTransferOutput>.Invalid(message);

    private static UseCaseResult<StockTransferOutput> Conflict(
        string message) =>
        UseCaseResult<StockTransferOutput>.Conflict(message);
}
