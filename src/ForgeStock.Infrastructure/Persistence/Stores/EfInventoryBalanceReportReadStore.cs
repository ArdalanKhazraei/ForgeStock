
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfInventoryBalanceReportReadStore(
    ForgeStockDbContext db) : IInventoryBalanceReportReadStore
{
    public async Task<PagedResult<InventoryBalanceReportItem>> ListAsync(
        InventoryBalanceReportFilter filter,
        CancellationToken cancellationToken)
    {
        var balances = db.InventoryBalances
            .AsNoTracking()
            .AsQueryable();

        if (filter.ProductId.HasValue)
        {
            balances = balances.Where(
                balance => balance.ProductId == filter.ProductId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            balances = balances.Where(
                balance => balance.WarehouseId == filter.WarehouseId.Value);
        }

        var totalCount = await balances.CountAsync(cancellationToken);

        var query =
            from balance in balances
            join product in db.Products.AsNoTracking()
                on balance.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking()
                on balance.WarehouseId equals warehouse.Id
            orderby product.Sku,
                warehouse.Code,
                balance.ProductId,
                balance.WarehouseId
            select new InventoryBalanceReportItem(
                balance.ProductId,
                product.Sku,
                product.Name,
                balance.WarehouseId,
                warehouse.Code,
                warehouse.Name,
                balance.OnHandQuantity,
                balance.ReservedQuantity,
                balance.AvailableQuantity);

        var items = await query
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<InventoryBalanceReportItem>(
            items,
            filter.Page,
            filter.PageSize,
            totalCount);
    }
}
