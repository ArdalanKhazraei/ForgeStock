using ForgeStock.Application.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed record StockReservationHistoryFilter(
    Guid? ProductId = null,
    Guid? WarehouseId = null,
    string? Reference = null,
    StockReservationStatus? Status = null,
    DateTimeOffset? CreatedFromUtc = null,
    DateTimeOffset? CreatedToUtc = null,
    DateTimeOffset? CompletedFromUtc = null,
    DateTimeOffset? CompletedToUtc = null,
    int Page = 1,
    int PageSize = 20);

public sealed record StockReservationHistoryItem(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    decimal Quantity,
    string Reference,
    StockReservationStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public interface IStockReservationHistoryReadStore
{
    Task<PagedResult<StockReservationHistoryItem>> ListAsync(
        StockReservationHistoryFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads reservation history without changing reservation state or inventory.
/// </summary>
public sealed class StockReservationHistoryQueryService(
    IStockReservationHistoryReadStore store)
{
    public Task<PagedResult<StockReservationHistoryItem>> ListAsync(
        StockReservationHistoryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        return store.ListAsync(filter, cancellationToken);
    }
}
