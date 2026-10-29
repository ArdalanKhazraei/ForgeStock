using ForgeStock.Application.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed record StockMovementSummaryFilter(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? ProductId = null,
    Guid? WarehouseId = null);

public sealed record StockMovementTypeSummary(
    StockMovementType Type,
    int MovementCount,
    decimal QuantityDelta);

public sealed record StockMovementSummaryOutput(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int TotalMovementCount,
    decimal NetQuantityDelta,
    IReadOnlyList<StockMovementTypeSummary> ByType);

public interface IStockMovementSummaryReadStore
{
    Task<StockMovementSummaryOutput> GetAsync(
        StockMovementSummaryFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads aggregate movement statistics without modifying inventory.
/// </summary>
public sealed class StockMovementSummaryQueryService(
    IStockMovementSummaryReadStore store)
{
    public async Task<
        UseCaseResult<StockMovementSummaryOutput>> GetAsync(
        StockMovementSummaryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.ProductId == Guid.Empty)
        {
            return UseCaseResult<StockMovementSummaryOutput>.Invalid(
                "Product ID cannot be empty.");
        }

        if (filter.WarehouseId == Guid.Empty)
        {
            return UseCaseResult<StockMovementSummaryOutput>.Invalid(
                "Warehouse ID cannot be empty.");
        }

        if (filter.FromUtc > filter.ToUtc)
        {
            return UseCaseResult<StockMovementSummaryOutput>.Invalid(
                "The start date must be earlier than or equal to the end date.");
        }

        var result = await store.GetAsync(filter, cancellationToken);

        return UseCaseResult<StockMovementSummaryOutput>.Success(result);
    }
}
