using ForgeStock.Application.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public sealed record StockMovementHistoryFilter(
    Guid? ProductId = null,
    Guid? WarehouseId = null,
    StockMovementType? Type = null,
    string? Reference = null,
    Guid? OperationId = null,
    DateTimeOffset? OccurredFromUtc = null,
    DateTimeOffset? OccurredToUtc = null,
    int Page = 1,
    int PageSize = 20);

public sealed record StockMovementHistoryItem(
    Guid Id,
    Guid ProductId,
    Guid WarehouseId,
    StockMovementType Type,
    decimal QuantityDelta,
    string Reference,
    Guid OperationId,
    Guid? RelatedWarehouseId,
    DateTimeOffset OccurredAtUtc,
    string? ActorId);

public interface IStockMovementHistoryReadStore
{
    Task<PagedResult<StockMovementHistoryItem>> ListAsync(
        StockMovementHistoryFilter filter,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads immutable stock movement history without modifying inventory.
/// </summary>
public sealed class StockMovementHistoryQueryService(
    IStockMovementHistoryReadStore store)
{
    public Task<PagedResult<StockMovementHistoryItem>> ListAsync(
        StockMovementHistoryFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        return store.ListAsync(filter, cancellationToken);
    }
}
