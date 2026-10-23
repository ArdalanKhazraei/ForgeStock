using ForgeStock.Application.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public interface IInventoryBalanceReadStore
{
    Task<InventoryBalance?> GetAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken);
}

/// <summary>Reads the persisted inventory balance for a product/warehouse pair.</summary>
public sealed class InventoryBalanceQueryService(
    IInventoryBalanceReadStore store)
{
    public async Task<UseCaseResult<InventoryBalanceOutput>> GetAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken = default)
    {
        if (productId == Guid.Empty)
        {
            return UseCaseResult<InventoryBalanceOutput>.Invalid(
                "Product ID is required.");
        }

        if (warehouseId == Guid.Empty)
        {
            return UseCaseResult<InventoryBalanceOutput>.Invalid(
                "Warehouse ID is required.");
        }

        var balance = await store.GetAsync(
            productId, warehouseId, cancellationToken);

        if (balance is null)
        {
            return UseCaseResult<InventoryBalanceOutput>.NotFound(
                "Inventory balance was not found.");
        }

        return UseCaseResult<InventoryBalanceOutput>.Success(
            new InventoryBalanceOutput(
                balance.ProductId,
                balance.WarehouseId,
                balance.OnHandQuantity,
                balance.ReservedQuantity,
                balance.AvailableQuantity));
    }
}
