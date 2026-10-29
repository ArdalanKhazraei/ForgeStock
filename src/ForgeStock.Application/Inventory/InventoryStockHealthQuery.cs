using ForgeStock.Application.Common;

namespace ForgeStock.Application.Inventory;

public sealed record StockHealthReportFilter(
    Guid? ProductId,
    Guid? WarehouseId,
    int Page,
    int PageSize);

public sealed record LowStockReportItem(
    Guid ProductId,
    string ProductSku,
    string ProductName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    decimal OnHandQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity,
    decimal ReorderLevel,
    decimal ShortageQuantity);

public sealed record InventoryValuationItem(
    Guid ProductId,
    string ProductSku,
    string ProductName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    decimal OnHandQuantity,
    decimal ReservedQuantity,
    decimal StandardUnitCost,
    decimal InventoryValue);

public sealed record InventoryValuationReport(
    PagedResult<InventoryValuationItem> Page,
    decimal TotalInventoryValue);

public interface IInventoryStockHealthReadStore
{
    Task<PagedResult<LowStockReportItem>> ListLowStockAsync(
        StockHealthReportFilter filter,
        CancellationToken cancellationToken);

    Task<InventoryValuationReport> GetValuationAsync(
        StockHealthReportFilter filter,
        CancellationToken cancellationToken);
}

public sealed class LowStockReportQueryService(
    IInventoryStockHealthReadStore store)
{
    public async Task<
        UseCaseResult<PagedResult<LowStockReportItem>>> ListAsync(
        StockHealthReportFilter filter,
        CancellationToken cancellationToken = default)
    {
        var error = Validate(filter);

        if (error is not null)
        {
            return UseCaseResult<PagedResult<LowStockReportItem>>
                .Invalid(error);
        }

        var result = await store.ListLowStockAsync(
            filter, cancellationToken);

        return UseCaseResult<PagedResult<LowStockReportItem>>
            .Success(result);
    }

    internal static string? Validate(StockHealthReportFilter filter)
    {
        if (filter.ProductId == Guid.Empty)
        {
            return "Product ID cannot be empty.";
        }

        if (filter.WarehouseId == Guid.Empty)
        {
            return "Warehouse ID cannot be empty.";
        }

        if (filter.Page < 1)
        {
            return "Page must be at least 1.";
        }

        if (filter.PageSize is < 1 or > 100)
        {
            return "Page size must be between 1 and 100.";
        }

        if (filter.Page > int.MaxValue / filter.PageSize)
        {
            return "The requested page is too large.";
        }

        return null;
    }
}

public sealed class InventoryValuationReportQueryService(
    IInventoryStockHealthReadStore store)
{
    public async Task<UseCaseResult<InventoryValuationReport>> GetAsync(
        StockHealthReportFilter filter,
        CancellationToken cancellationToken = default)
    {
        var error = LowStockReportQueryService.Validate(filter);

        if (error is not null)
        {
            return UseCaseResult<InventoryValuationReport>.Invalid(error);
        }

        var result = await store.GetValuationAsync(
            filter, cancellationToken);

        return UseCaseResult<InventoryValuationReport>.Success(result);
    }
}
