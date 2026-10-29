using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfStockReservationHistoryReadStore(
    ForgeStockDbContext dbContext)
    : IStockReservationHistoryReadStore
{
    public async Task<PagedResult<StockReservationHistoryItem>> ListAsync(
        StockReservationHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        IQueryable<StockReservation> query = dbContext.StockReservations
            .AsNoTracking();

        if (filter.ProductId.HasValue)
        {
            query = query.Where(
                reservation =>
                    reservation.ProductId == filter.ProductId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(
                reservation =>
                    reservation.WarehouseId == filter.WarehouseId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Reference))
        {
            var reference = filter.Reference.Trim();

            query = query.Where(
                reservation => reservation.Reference == reference);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(
                reservation => reservation.Status == filter.Status.Value);
        }

        if (filter.CreatedFromUtc.HasValue)
        {
            query = query.Where(
                reservation =>
                    reservation.CreatedAtUtc >= filter.CreatedFromUtc.Value);
        }

        if (filter.CreatedToUtc.HasValue)
        {
            query = query.Where(
                reservation =>
                    reservation.CreatedAtUtc <= filter.CreatedToUtc.Value);
        }

        if (filter.CompletedFromUtc.HasValue)
        {
            query = query.Where(
                reservation =>
                    reservation.CompletedAtUtc.HasValue
                    && reservation.CompletedAtUtc.Value
                        >= filter.CompletedFromUtc.Value);
        }

        if (filter.CompletedToUtc.HasValue)
        {
            query = query.Where(
                reservation =>
                    reservation.CompletedAtUtc.HasValue
                    && reservation.CompletedAtUtc.Value
                        <= filter.CompletedToUtc.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var skip = (filter.Page - 1) * filter.PageSize;

        var items = await query
            .OrderByDescending(reservation => reservation.CreatedAtUtc)
            .ThenByDescending(reservation => reservation.Id)
            .Skip(skip)
            .Take(filter.PageSize)
            .Select(reservation => new StockReservationHistoryItem(
                reservation.Id,
                reservation.ProductId,
                reservation.WarehouseId,
                reservation.Quantity,
                reservation.Reference,
                reservation.Status,
                reservation.CreatedAtUtc,
                reservation.CompletedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<StockReservationHistoryItem>(
            items,
            filter.Page,
            filter.PageSize,
            totalCount);
    }
}
