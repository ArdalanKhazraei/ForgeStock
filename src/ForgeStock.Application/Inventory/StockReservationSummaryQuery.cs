using ForgeStock.Application.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed record StockReservationSummaryFilter(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    Guid? ProductId = null,
    Guid? WarehouseId = null);

public sealed record StockReservationStatusSummary(
    StockReservationStatus Status,
    int ReservationCount,
    decimal TotalQuantity);

public sealed record StockReservationSummaryOutput(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    int TotalReservationCount,
    decimal TotalQuantity,
    IReadOnlyList<StockReservationStatusSummary> ByStatus);

public interface IStockReservationSummaryReadStore
{
    Task<StockReservationSummaryOutput> GetAsync(
        StockReservationSummaryFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads aggregate reservation statistics without changing reservations
/// or inventory balances.
/// </summary>
public sealed class StockReservationSummaryQueryService(
    IStockReservationSummaryReadStore store)
{
    public async Task<
        UseCaseResult<StockReservationSummaryOutput>> GetAsync(
        StockReservationSummaryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.ProductId == Guid.Empty)
        {
            return UseCaseResult<StockReservationSummaryOutput>.Invalid(
                "Product ID cannot be empty.");
        }

        if (filter.WarehouseId == Guid.Empty)
        {
            return UseCaseResult<StockReservationSummaryOutput>.Invalid(
                "Warehouse ID cannot be empty.");
        }

        if (filter.FromUtc > filter.ToUtc)
        {
            return UseCaseResult<StockReservationSummaryOutput>.Invalid(
                "The start date must be earlier than or equal to the end date.");
        }

        var result = await store.GetAsync(
            filter,
            cancellationToken);

        return UseCaseResult<StockReservationSummaryOutput>.Success(result);
    }
}
