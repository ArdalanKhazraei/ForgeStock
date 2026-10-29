using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfStockTransferSummaryReadStore(
    ForgeStockDbContext dbContext)
    : IStockTransferSummaryReadStore
{
    public async Task<StockTransferSummaryOutput> GetAsync(
        StockTransferSummaryFilter filter,
        CancellationToken cancellationToken)
    {
        // A successful transfer has one TransferOut and one TransferIn.
        // Count only TransferOut so each transfer contributes exactly once.
        var query = dbContext.StockMovements
            .AsNoTracking()
            .Where(movement =>
                movement.Type == StockMovementType.TransferOut
                && movement.RelatedWarehouseId.HasValue
                && movement.OccurredAtUtc >= filter.FromUtc
                && movement.OccurredAtUtc <= filter.ToUtc);

        if (filter.ProductId.HasValue)
        {
            query = query.Where(
                movement => movement.ProductId == filter.ProductId.Value);
        }

        if (filter.SourceWarehouseId.HasValue)
        {
            query = query.Where(
                movement =>
                    movement.WarehouseId == filter.SourceWarehouseId.Value);
        }

        if (filter.DestinationWarehouseId.HasValue)
        {
            query = query.Where(
                movement =>
                    movement.RelatedWarehouseId
                    == filter.DestinationWarehouseId.Value);
        }

        // Group and aggregate in PostgreSQL. QuantityDelta is negative
        // for TransferOut, so negate it to report a positive quantity.
        var aggregates = await query
            .GroupBy(movement => new
            {
                SourceWarehouseId = movement.WarehouseId,
                DestinationWarehouseId = movement.RelatedWarehouseId
            })
            .Select(group => new
            {
                group.Key.SourceWarehouseId,
                group.Key.DestinationWarehouseId,
                TransferCount = group.Count(),
                TotalQuantity = group.Sum(
                    movement => -movement.QuantityDelta)
            })
            .OrderBy(summary => summary.SourceWarehouseId)
            .ThenBy(summary => summary.DestinationWarehouseId)
            .ToListAsync(cancellationToken);

        var byRoute = aggregates
            .Select(summary => new StockTransferRouteSummary(
                summary.SourceWarehouseId,
                summary.DestinationWarehouseId!.Value,
                summary.TransferCount,
                summary.TotalQuantity))
            .ToArray();

        return new StockTransferSummaryOutput(
            filter.FromUtc,
            filter.ToUtc,
            byRoute.Sum(route => route.TransferCount),
            byRoute.Sum(route => route.TotalQuantity),
            byRoute);
    }
}
