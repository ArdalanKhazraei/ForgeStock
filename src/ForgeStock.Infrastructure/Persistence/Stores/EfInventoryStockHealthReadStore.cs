using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfInventoryStockHealthReadStore(
    ForgeStockDbContext db) : IInventoryStockHealthReadStore
{
    public async Task<PagedResult<LowStockReportItem>> ListLowStockAsync(
        StockHealthReportFilter filter,
        CancellationToken cancellationToken)
    {
        var query =
            from balance in db.InventoryBalances.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on balance.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking()
                on balance.WarehouseId equals warehouse.Id
            where product.ReorderLevel > 0m
                && balance.OnHandQuantity - balance.ReservedQuantity
                    <= product.ReorderLevel
            select new
            {
                Balance = balance,
                Product = product,
                Warehouse = warehouse
            };

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x =>
                x.Balance.ProductId == filter.ProductId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x =>
                x.Balance.WarehouseId == filter.WarehouseId.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.Product.Sku)
            .ThenBy(x => x.Warehouse.Code)
            .ThenBy(x => x.Balance.ProductId)
            .ThenBy(x => x.Balance.WarehouseId)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(x => new LowStockReportItem(
                x.Product.Id,
                x.Product.Sku,
                x.Product.Name,
                x.Warehouse.Id,
                x.Warehouse.Code,
                x.Warehouse.Name,
                x.Balance.OnHandQuantity,
                x.Balance.ReservedQuantity,
                x.Balance.OnHandQuantity - x.Balance.ReservedQuantity,
                x.Product.ReorderLevel,
                x.Product.ReorderLevel
                    - (x.Balance.OnHandQuantity
                        - x.Balance.ReservedQuantity)))
            .ToListAsync(cancellationToken);

        return new PagedResult<LowStockReportItem>(
            items, filter.Page, filter.PageSize, totalCount);
    }

    public async Task<InventoryValuationReport> GetValuationAsync(
        StockHealthReportFilter filter,
        CancellationToken cancellationToken)
    {
        var query =
            from balance in db.InventoryBalances.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on balance.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking()
                on balance.WarehouseId equals warehouse.Id
            select new
            {
                Balance = balance,
                Product = product,
                Warehouse = warehouse
            };

        if (filter.ProductId.HasValue)
        {
            query = query.Where(x =>
                x.Balance.ProductId == filter.ProductId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(x =>
                x.Balance.WarehouseId == filter.WarehouseId.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var totalInventoryValue = await query
            .Select(x =>
                x.Balance.OnHandQuantity * x.Product.StandardUnitCost)
            .SumAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.Product.Sku)
            .ThenBy(x => x.Warehouse.Code)
            .ThenBy(x => x.Balance.ProductId)
            .ThenBy(x => x.Balance.WarehouseId)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(x => new InventoryValuationItem(
                x.Product.Id,
                x.Product.Sku,
                x.Product.Name,
                x.Warehouse.Id,
                x.Warehouse.Code,
                x.Warehouse.Name,
                x.Balance.OnHandQuantity,
                x.Balance.ReservedQuantity,
                x.Product.StandardUnitCost,
                x.Balance.OnHandQuantity * x.Product.StandardUnitCost))
            .ToListAsync(cancellationToken);

        return new InventoryValuationReport(
            new PagedResult<InventoryValuationItem>(
                items, filter.Page, filter.PageSize, totalCount),
            totalInventoryValue);
    }
}
