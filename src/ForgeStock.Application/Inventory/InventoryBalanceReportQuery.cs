
using ForgeStock.Application.Common;

namespace ForgeStock.Application.Inventory;

public sealed record InventoryBalanceReportFilter(
    Guid? ProductId,
    Guid? WarehouseId,
    int Page,
    int PageSize);

public sealed record InventoryBalanceReportItem(
    Guid ProductId,
    string ProductSku,
    string ProductName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    decimal OnHandQuantity,
    decimal ReservedQuantity,
    decimal AvailableQuantity);

public interface IInventoryBalanceReportReadStore
{
    Task<PagedResult<InventoryBalanceReportItem>> ListAsync(
        InventoryBalanceReportFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Queries inventory balances for reporting without changing inventory state.
/// </summary>
public sealed class InventoryBalanceReportQueryService(
    IInventoryBalanceReportReadStore store)
{
    public async Task<
        UseCaseResult<PagedResult<InventoryBalanceReportItem>>> ListAsync(
        InventoryBalanceReportFilter filter,
        CancellationToken cancellationToken = default)
    {
        if (filter.ProductId == Guid.Empty)
        {
            return UseCaseResult<
                PagedResult<InventoryBalanceReportItem>>.Invalid(
                "Product ID cannot be empty.");
        }

        if (filter.WarehouseId == Guid.Empty)
        {
            return UseCaseResult<
                PagedResult<InventoryBalanceReportItem>>.Invalid(
                "Warehouse ID cannot be empty.");
        }

        if (filter.Page < 1)
        {
            return UseCaseResult<
                PagedResult<InventoryBalanceReportItem>>.Invalid(
                "Page must be at least 1.");
        }

        if (filter.PageSize is < 1 or > 100)
        {
            return UseCaseResult<
                PagedResult<InventoryBalanceReportItem>>.Invalid(
                "Page size must be between 1 and 100.");
        }

        if (filter.Page > int.MaxValue / filter.PageSize)
        {
            return UseCaseResult<
                PagedResult<InventoryBalanceReportItem>>.Invalid(
                "The requested page is too large.");
        }

        var result = await store.ListAsync(filter, cancellationToken);

        return UseCaseResult<
            PagedResult<InventoryBalanceReportItem>>.Success(result);
    }
}
