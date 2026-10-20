using ForgeStock.Application.Common;
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed class StockTransferService(IInventoryOperationStore store)
{
    public async Task<UseCaseResult<StockTransferOutput>> TransferAsync(
        TransferStockInput input,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await store.ExecuteInTransactionAsync(
                async (session, token) =>
                {
                    if (input.SourceWarehouseId == input.DestinationWarehouseId)
                    {
                        return Invalid(
                            "Source and destination warehouses must be different.");
                    }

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
                            "Transfers require an active product.");
                    }

                    var sourceWarehouse = await session.GetWarehouseAsync(
                        input.SourceWarehouseId, token);

                    if (sourceWarehouse is null)
                    {
                        return NotFound(
                            $"Source warehouse '{input.SourceWarehouseId}' was not found.");
                    }

                    if (!sourceWarehouse.IsActive)
                    {
                        return Invalid(
                            "The source warehouse is inactive.");
                    }

                    var destinationWarehouse = await session.GetWarehouseAsync(
                        input.DestinationWarehouseId, token);

                    if (destinationWarehouse is null)
                    {
                        return NotFound(
                            $"Destination warehouse '{input.DestinationWarehouseId}' was not found.");
                    }

                    if (!destinationWarehouse.IsActive)
                    {
                        return Invalid(
                            "The destination warehouse is inactive.");
                    }

                    var sourceBalance = await session.GetBalanceAsync(
                        input.ProductId, input.SourceWarehouseId, token);

                    if (sourceBalance is null)
                    {
                        return Invalid(
                            "The source warehouse has no inventory available to transfer.");
                    }

                    // ShipStock checks available stock, preserving reserved units.
                    sourceBalance.ShipStock(input.Quantity);

                    var destinationBalance = await session.GetBalanceAsync(
                        input.ProductId, input.DestinationWarehouseId, token);

                    if (destinationBalance is null)
                    {
                        destinationBalance = new InventoryBalance(
                            input.ProductId,
                            input.DestinationWarehouseId);

                        session.AddBalance(destinationBalance);
                    }

                    destinationBalance.ReceiveStock(input.Quantity);

                    var operationId = Guid.NewGuid();

                    var outboundMovement = new StockMovement(
                        input.ProductId,
                        input.SourceWarehouseId,
                        StockMovementType.TransferOut,
                        -input.Quantity,
                        input.Reference,
                        operationId,
                        input.DestinationWarehouseId);

                    var inboundMovement = new StockMovement(
                        input.ProductId,
                        input.DestinationWarehouseId,
                        StockMovementType.TransferIn,
                        input.Quantity,
                        input.Reference,
                        operationId,
                        input.SourceWarehouseId);

                    session.AddMovement(outboundMovement);
                    session.AddMovement(inboundMovement);

                    await session.SaveChangesAsync(token);

                    return UseCaseResult<StockTransferOutput>.Success(
                        new StockTransferOutput(
                            operationId,
                            outboundMovement.Id,
                            inboundMovement.Id,
                            ToOutput(sourceBalance),
                            ToOutput(destinationBalance)));
                },
                cancellationToken);
        }
        catch (DomainException exception)
        {
            return Invalid(exception.Message);
        }
    }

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
}