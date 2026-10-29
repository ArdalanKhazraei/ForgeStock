
using ForgeStock.Application.Inventory;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfStockMovementSummaryReadStore(
    ForgeStockDbContext dbContext)
    : IStockMovementSummaryReadStore
{
    public async Task<StockMovementSummaryOutput> GetAsync(
        StockMovementSummaryFilter filter,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockMovements
            .AsNoTracking()
            .Where(movement =>
                movement.OccurredAtUtc >= filter.FromUtc
                && movement.OccurredAtUtc <= filter.ToUtc);

        if (filter.ProductId.HasValue)
        {
            query = query.Where(
                movement => movement.ProductId == filter.ProductId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(
                movement => movement.WarehouseId == filter.WarehouseId.Value);
        }

        var aggregates = await query
            .GroupBy(movement => movement.Type)
            .Select(group => new
            {
                Type = group.Key,
                MovementCount = group.Count(),
                QuantityDelta = group.Sum(
                    movement => movement.QuantityDelta)
            })
            .OrderBy(summary => summary.Type)
            .ToListAsync(cancellationToken);

        var byType = aggregates
            .Select(summary => new StockMovementTypeSummary(
                summary.Type,
                summary.MovementCount,
                summary.QuantityDelta))
            .ToArray();

        return new StockMovementSummaryOutput(
            filter.FromUtc,
            filter.ToUtc,
            byType.Sum(summary => summary.MovementCount),
            byType.Sum(summary => summary.QuantityDelta),
            byType);
    }
}
