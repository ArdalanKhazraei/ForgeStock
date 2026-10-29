using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfStockReservationSummaryReadStore(
    ForgeStockDbContext dbContext)
    : IStockReservationSummaryReadStore
{
    public async Task<StockReservationSummaryOutput> GetAsync(
        StockReservationSummaryFilter filter,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockReservations
            .AsNoTracking()
            .Where(reservation =>
                reservation.CreatedAtUtc >= filter.FromUtc
                && reservation.CreatedAtUtc <= filter.ToUtc);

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

        var aggregates = await query
            .GroupBy(reservation => reservation.Status)
            .Select(group => new
            {
                Status = group.Key,
                ReservationCount = group.Count(),
                TotalQuantity = group.Sum(
                    reservation => reservation.Quantity)
            })
            .OrderBy(summary => summary.Status)
            .ToListAsync(cancellationToken);

        var byStatus = aggregates
            .Select(summary => new StockReservationStatusSummary(
                summary.Status,
                summary.ReservationCount,
                summary.TotalQuantity))
            .ToArray();

        return new StockReservationSummaryOutput(
            filter.FromUtc,
            filter.ToUtc,
            byStatus.Sum(summary => summary.ReservationCount),
            byStatus.Sum(summary => summary.TotalQuantity),
            byStatus);
    }
}
