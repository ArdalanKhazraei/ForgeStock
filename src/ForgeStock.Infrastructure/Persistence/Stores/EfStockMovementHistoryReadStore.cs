using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfStockMovementHistoryReadStore(
    ForgeStockDbContext dbContext)
    : IStockMovementHistoryReadStore
{
    public async Task<PagedResult<StockMovementHistoryItem>> ListAsync(
        StockMovementHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        IQueryable<StockMovement> query = dbContext.StockMovements
            .AsNoTracking();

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

        if (filter.Type.HasValue)
        {
            query = query.Where(
                movement => movement.Type == filter.Type.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Reference))
        {
            var reference = filter.Reference.Trim();

            query = query.Where(
                movement => movement.Reference == reference);
        }

        if (filter.OperationId.HasValue)
        {
            query = query.Where(
                movement => movement.OperationId == filter.OperationId.Value);
        }

        if (filter.OccurredFromUtc.HasValue)
        {
            query = query.Where(
                movement =>
                    movement.OccurredAtUtc >= filter.OccurredFromUtc.Value);
        }

        if (filter.OccurredToUtc.HasValue)
        {
            query = query.Where(
                movement =>
                    movement.OccurredAtUtc <= filter.OccurredToUtc.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var skip = (filter.Page - 1) * filter.PageSize;

        var items = await query
            .OrderByDescending(movement => movement.OccurredAtUtc)
            .ThenByDescending(movement => movement.Id)
            .Skip(skip)
            .Take(filter.PageSize)
            .Select(movement => new StockMovementHistoryItem(
                movement.Id,
                movement.ProductId,
                movement.WarehouseId,
                movement.Type,
                movement.QuantityDelta,
                movement.Reference,
                movement.OperationId,
                movement.RelatedWarehouseId,
                movement.OccurredAtUtc,
                movement.ActorId))
            .ToListAsync(cancellationToken);

        return new PagedResult<StockMovementHistoryItem>(
            items,
            filter.Page,
            filter.PageSize,
            totalCount);
    }
}
