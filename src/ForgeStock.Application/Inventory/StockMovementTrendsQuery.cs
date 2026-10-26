
using ForgeStock.Application.Common;

namespace ForgeStock.Application.Inventory;

public sealed record StockMovementTrendsFilter(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? ProductId = null,
    Guid? WarehouseId = null);

public sealed record StockMovementTrendBucket(
    DateTimeOffset BucketStartUtc,
    int ReceiptCount,
    decimal ReceivedQuantity,
    int ShipmentCount,
    decimal ShippedQuantity);

public sealed record StockMovementTrendsOutput(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    IReadOnlyList<StockMovementTrendBucket> Buckets);

public interface IStockMovementTrendsReadStore
{
    Task<StockMovementTrendsOutput> GetAsync(
        StockMovementTrendsFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads daily receipt and shipment trends without modifying inventory.
/// </summary>
public sealed class StockMovementTrendsQueryService(
    IStockMovementTrendsReadStore store)
{
    public async Task<UseCaseResult<StockMovementTrendsOutput>> GetAsync(
        StockMovementTrendsFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.ProductId == Guid.Empty)
        {
            return UseCaseResult<StockMovementTrendsOutput>.Invalid(
                "Product ID cannot be empty.");
        }

        if (filter.WarehouseId == Guid.Empty)
        {
            return UseCaseResult<StockMovementTrendsOutput>.Invalid(
                "Warehouse ID cannot be empty.");
        }

        if (filter.FromUtc >= filter.ToUtc)
        {
            return UseCaseResult<StockMovementTrendsOutput>.Invalid(
                "The start date must be earlier than the end date.");
        }

        var result = await store.GetAsync(
            filter,
            cancellationToken);

        return UseCaseResult<StockMovementTrendsOutput>.Success(result);
    }
}
