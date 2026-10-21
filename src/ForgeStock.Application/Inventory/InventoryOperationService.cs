using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed class InventoryOperationService(
    IInventoryOperationStore store)
{
    public Task<UseCaseResult<InventoryOperationOutput>> ReceiveAsync(
        ReceiveStockInput input,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            input.ProductId,
            input.WarehouseId,
            input.Quantity,
            input.Reference,
            StockMovementType.Receipt,
            cancellationToken);

    public Task<UseCaseResult<InventoryOperationOutput>> ShipAsync(
        ShipStockInput input,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            input.ProductId,
            input.WarehouseId,
            -input.Quantity,
            input.Reference,
            StockMovementType.Shipment,
            cancellationToken);

    public Task<UseCaseResult<InventoryOperationOutput>> AdjustAsync(
        AdjustStockInput input,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(
            input.ProductId,
            input.WarehouseId,
            input.QuantityDelta,
            input.Reference,
            StockMovementType.Adjustment,
            cancellationToken);

    private async Task<UseCaseResult<InventoryOperationOutput>> ExecuteAsync(
        Guid productId,
        Guid warehouseId,
        decimal quantityDelta,
        string reference,
        StockMovementType movementType,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await store.ExecuteInTransactionAsync(
                async (session, token) =>
                {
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

                    var operationId = Guid.NewGuid();

                    var movement = new StockMovement(
                        productId,
                        warehouseId,
                        movementType,
                        quantityDelta,
                        reference,
                        operationId);

                    session.AddMovement(movement);

                    await session.SaveChangesAsync(token);

                    return UseCaseResult<InventoryOperationOutput>.Success(
                        InventoryOperationOutput.Create(
                            operationId, movement, balance));
                },
                cancellationToken);

            return result;
        }
        catch (DomainException exception)
        {
            return UseCaseResult<InventoryOperationOutput>.Invalid(
                exception.Message);
        }

        catch (InventoryConcurrencyException exception)
        {
            return UseCaseResult<InventoryOperationOutput>.Conflict(
                exception.Message);
        }
    }
}