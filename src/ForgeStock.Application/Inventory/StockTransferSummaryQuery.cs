using ForgeStock.Application.Common;

namespace ForgeStock.Application.Inventory;

public sealed record StockTransferSummaryFilter(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? ProductId = null,
    Guid? SourceWarehouseId = null,
    Guid? DestinationWarehouseId = null);

public sealed record StockTransferRouteSummary(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    int TransferCount,
    decimal TotalQuantity);

public sealed record StockTransferSummaryOutput(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int TotalTransferCount,
    decimal TotalQuantity,
    IReadOnlyList<StockTransferRouteSummary> ByRoute);

public interface IStockTransferSummaryReadStore
{
    Task<StockTransferSummaryOutput> GetAsync(
        StockTransferSummaryFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads transfer statistics without modifying inventory.
/// A transfer is counted once, using its TransferOut movement.
/// </summary>
public sealed class StockTransferSummaryQueryService(
    IStockTransferSummaryReadStore store)
{
    public async Task<
        UseCaseResult<StockTransferSummaryOutput>> GetAsync(
        StockTransferSummaryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.ProductId == Guid.Empty)
        {
            return UseCaseResult<StockTransferSummaryOutput>.Invalid(
                "Product ID cannot be empty.");
        }

        if (filter.SourceWarehouseId == Guid.Empty)
        {
            return UseCaseResult<StockTransferSummaryOutput>.Invalid(
                "Source warehouse ID cannot be empty.");
        }

        if (filter.DestinationWarehouseId == Guid.Empty)
        {
            return UseCaseResult<StockTransferSummaryOutput>.Invalid(
                "Destination warehouse ID cannot be empty.");
        }

        if (filter.SourceWarehouseId.HasValue
            && filter.DestinationWarehouseId.HasValue
            && filter.SourceWarehouseId == filter.DestinationWarehouseId)
        {
            return UseCaseResult<StockTransferSummaryOutput>.Invalid(
                "Source and destination warehouses must be different.");
        }

        if (filter.FromUtc > filter.ToUtc)
        {
            return UseCaseResult<StockTransferSummaryOutput>.Invalid(
                "The start date must be earlier than or equal to the end date.");
        }

        var result = await store.GetAsync(
            filter,
            cancellationToken);

        return UseCaseResult<StockTransferSummaryOutput>.Success(result);
    }
}
