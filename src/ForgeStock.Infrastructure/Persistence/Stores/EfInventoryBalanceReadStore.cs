using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfInventoryBalanceReadStore(
    ForgeStockDbContext db) : IInventoryBalanceReadStore
{
    public Task<InventoryBalance?> GetAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken) =>
        db.InventoryBalances
            .AsNoTracking()
            .SingleOrDefaultAsync(
                balance => balance.ProductId == productId
                    && balance.WarehouseId == warehouseId,
                cancellationToken);
}
