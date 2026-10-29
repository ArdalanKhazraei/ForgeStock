using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed class InventoryOperationService(
    IInventoryOperationStore store)
{
    public Task<UseCaseResult<InventoryOperationOutput>> ReceiveAsync(
        ReceiveStockInput input,
        CancellationToken cancellationToken = default,
        string? actorId = null) =>
        ExecuteAsync(
            input.ProductId,
            input.WarehouseId,
            input.Quantity,
            input.Reference,
            StockMovementType.Receipt,
            input.OperationId,
            actorId,
            cancellationToken);

    public Task<UseCaseResult<InventoryOperationOutput>> ShipAsync(
        ShipStockInput input,
        CancellationToken cancellationToken = default,
        string? actorId = null) =>
        ExecuteAsync(
            input.ProductId,
            input.WarehouseId,
            -input.Quantity,
            input.Reference,
            StockMovementType.Shipment,
            input.OperationId,
            actorId,
            cancellationToken);

    public Task<UseCaseResult<InventoryOperationOutput>> AdjustAsync(
        AdjustStockInput input,
        CancellationToken cancellationToken = default,
        string? actorId = null) =>
        ExecuteAsync(
            input.ProductId,
            input.WarehouseId,
            input.QuantityDelta,
            input.Reference,
            StockMovementType.Adjustment,
            input.OperationId,
            actorId,
            cancellationToken);

    private async Task<UseCaseResult<InventoryOperationOutput>> ExecuteAsync(
        Guid productId,
        Guid warehouseId,
        decimal quantityDelta,
        string reference,
        StockMovementType movementType,
        Guid? requestedOperationId,
        string? actorId,
        CancellationToken cancellationToken)
    {
        if (requestedOperationId == Guid.Empty)
        {
            return UseCaseResult<InventoryOperationOutput>.Invalid(
                "Operation ID cannot be empty.");
        }

        var operationId = requestedOperationId ?? Guid.NewGuid();
        var normalizedReference = reference?.Trim() ?? string.Empty;

        try
        {
            return await store.ExecuteInTransactionAsync(
                async (session, token) =>
                {
                    if (requestedOperationId.HasValue)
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
                                productId,
                                warehouseId,
                                quantityDelta,
                                normalizedReference,
                                movementType,
                                token);
                        }
                    }

                    var product = await session.GetProductAsync(
                        productId, token);

                    if (product is null)
                    {
                        return UseCaseResult<InventoryOperationOutput>.NotFound(
                            $"Product '{productId}' was not found.");
                    }

                    if (!product.IsActive)
                    {
                        return UseCaseResult<InventoryOperationOutput>.Invalid(
                            "Stock operations require an active product.");
                    }

                    var warehouse = await session.GetWarehouseAsync(
                        warehouseId, token);

                    if (warehouse is null)
                    {
                        return UseCaseResult<InventoryOperationOutput>.NotFound(
                            $"Warehouse '{warehouseId}' was not found.");
                    }

                    if (!warehouse.IsActive)
                    {
                        return UseCaseResult<InventoryOperationOutput>.Invalid(
                            "Stock operations require an active warehouse.");
                    }

                    var balance = await session.GetBalanceAsync(
                        productId, warehouseId, token);

                    if (balance is null)
                    {
                        balance = new InventoryBalance(
                            productId, warehouseId);

                        session.AddBalance(balance);
                    }

                    // Claim the key inside this transaction. Saving it before
                    // mutating stock lets PostgreSQL arbitrate concurrent claims.
                    // Any later domain failure rolls back the entire transaction.
                    if (requestedOperationId.HasValue)
                    {
                        session.AddOperationKey(
                            new InventoryOperationKey(
                                operationId,
                                productId,
                                warehouseId,
                                movementType,
                                quantityDelta,
                                normalizedReference));

                        await session.SaveChangesAsync(token);
                    }

                    if (movementType == StockMovementType.Receipt)
                    {
                        balance.ReceiveStock(quantityDelta);
                    }
                    else if (movementType == StockMovementType.Shipment)
                    {
                        balance.ShipStock(-quantityDelta);
                    }
                    else
                    {
                        if (quantityDelta == 0m)
                        {
                            throw new DomainException(
                                "Adjustment quantity cannot be zero.");
                        }

                        if (quantityDelta > 0m)
                        {
                            balance.ReceiveStock(quantityDelta);
                        }
                        else
                        {
                            balance.ShipStock(-quantityDelta);
                        }
                    }

                    var movement = new StockMovement(
                        productId,
                        warehouseId,
                        movementType,
                        quantityDelta,
                        normalizedReference,
                        operationId,
                        actorId: actorId);

                    session.AddMovement(movement);
                    await session.SaveChangesAsync(token);

                    return UseCaseResult<InventoryOperationOutput>.Success(
                        InventoryOperationOutput.Create(
                            operationId, movement, balance));
                },
                cancellationToken);
        }
        catch (InventoryIdempotencyException)
        {
            // The competing transaction has claimed this key. Its transaction
            // must commit or roll back before PostgreSQL reports the key clash.
            return await ReplayAsync(
                operationId,
                productId,
                warehouseId,
                quantityDelta,
                normalizedReference,
                movementType,
                cancellationToken);
        }
        catch (InventoryConcurrencyException exception)
        {
            // A concurrent request with the same key can also encounter the
            // balance uniqueness/concurrency guard first. Prefer replay when
            // the matching idempotency record was committed.
            if (requestedOperationId.HasValue)
            {
                var replay = await TryReplayAsync(
                    operationId,
                    productId,
                    warehouseId,
                    quantityDelta,
                    normalizedReference,
                    movementType,
                    cancellationToken);

                if (replay is not null)
                {
                    return replay;
                }
            }

            return UseCaseResult<InventoryOperationOutput>.Conflict(
                exception.Message);
        }
        catch (DomainException exception)
        {
            return UseCaseResult<InventoryOperationOutput>.Invalid(
                exception.Message);
        }
    }

    private Task<UseCaseResult<InventoryOperationOutput>> ReplayAsync(
        Guid operationId,
        Guid productId,
        Guid warehouseId,
        decimal quantityDelta,
        string reference,
        StockMovementType movementType,
        CancellationToken cancellationToken) =>
        store.ExecuteInTransactionAsync(
            async (session, token) =>
            {
                var existingKey = await session.GetOperationKeyAsync(
                    operationId,
                    token);

                if (existingKey is null)
                {
                    return UseCaseResult<InventoryOperationOutput>.Conflict(
                        "The operation ID was claimed, but its record "
                        + "could not be found.");
                }

                return await ResolveExistingAsync(
                    session,
                    existingKey,
                    productId,
                    warehouseId,
                    quantityDelta,
                    reference,
                    movementType,
                    token);
            },
            cancellationToken);

    private async Task<UseCaseResult<InventoryOperationOutput>?> TryReplayAsync(
        Guid operationId,
        Guid productId,
        Guid warehouseId,
        decimal quantityDelta,
        string reference,
        StockMovementType movementType,
        CancellationToken cancellationToken)
    {
        return await store.ExecuteInTransactionAsync(
            async (session, token) =>
            {
                var existingKey = await session.GetOperationKeyAsync(
                    operationId,
                    token);

                if (existingKey is null)
                {
                    return null;
                }

                return await ResolveExistingAsync(
                    session,
                    existingKey,
                    productId,
                    warehouseId,
                    quantityDelta,
                    reference,
                    movementType,
                    token);
            },
            cancellationToken);
    }

    private static async Task<UseCaseResult<InventoryOperationOutput>>
        ResolveExistingAsync(
            IInventoryOperationSession session,
            InventoryOperationKey existingKey,
            Guid productId,
            Guid warehouseId,
            decimal quantityDelta,
            string reference,
            StockMovementType movementType,
            CancellationToken cancellationToken)
    {
        var matches =
            existingKey.ProductId == productId
            && existingKey.WarehouseId == warehouseId
            && existingKey.QuantityDelta == quantityDelta
            && existingKey.Reference == reference
            && existingKey.Type == movementType;

        if (!matches)
        {
            return UseCaseResult<InventoryOperationOutput>.Conflict(
                "This operation ID has already been used for a different request.");
        }

        var movement = await session.GetMovementByOperationIdAsync(
            existingKey.OperationId,
            cancellationToken);

        if (movement is null)
        {
            return UseCaseResult<InventoryOperationOutput>.Conflict(
                "The operation record exists, but its stock movement "
                + "could not be found.");
        }

        var balance = await session.GetBalanceAsync(
            productId,
            warehouseId,
            cancellationToken);

        if (balance is null)
        {
            return UseCaseResult<InventoryOperationOutput>.Conflict(
                "The operation record exists, but its inventory balance "
                + "could not be found.");
        }

        return UseCaseResult<InventoryOperationOutput>.Success(
            InventoryOperationOutput.Create(
                existingKey.OperationId,
                movement,
                balance));
    }
}
