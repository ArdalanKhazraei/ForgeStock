
using ForgeStock.Application.Inventory;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfStockMovementTrendsReadStore(
    ForgeStockDbContext dbContext)
    : IStockMovementTrendsReadStore
{
    public async Task<StockMovementTrendsOutput> GetAsync(
        StockMovementTrendsFilter filter,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Database
            .SqlQuery<StockMovementTrendSqlRow>($"""
                WITH days AS (
                    SELECT generate_series(
                        date_trunc(
                            'day',
                            {filter.FromUtc} AT TIME ZONE 'UTC'),
                        date_trunc(
                            'day',
                            ({filter.ToUtc} - INTERVAL '1 microsecond')
                                AT TIME ZONE 'UTC'),
                        INTERVAL '1 day'
                    ) AS "BucketStart"
                ),
                aggregates AS (
                    SELECT
                        date_trunc(
                            'day',
                            movement."OccurredAtUtc" AT TIME ZONE 'UTC'
                        ) AS "BucketStart",
                        COUNT(*) FILTER (
                            WHERE movement."Type" = 1
                        )::integer AS "ReceiptCount",
                        COALESCE(
                            SUM(movement."QuantityDelta") FILTER (
                                WHERE movement."Type" = 1
                            ),
                            0
                        )::numeric AS "ReceivedQuantity",
                        COUNT(*) FILTER (
                            WHERE movement."Type" = 2
                        )::integer AS "ShipmentCount",
                        COALESCE(
                            SUM(-movement."QuantityDelta") FILTER (
                                WHERE movement."Type" = 2
                            ),
                            0
                        )::numeric AS "ShippedQuantity"
                    FROM inventory.stock_movements AS movement
                    WHERE movement."OccurredAtUtc" >= {filter.FromUtc}
                      AND movement."OccurredAtUtc" < {filter.ToUtc}
                      AND (
                          CAST({filter.ProductId} AS uuid) IS NULL
                          OR movement."ProductId" =
                              CAST({filter.ProductId} AS uuid)
                      )
                      AND (
                          CAST({filter.WarehouseId} AS uuid) IS NULL
                          OR movement."WarehouseId" =
                              CAST({filter.WarehouseId} AS uuid)
                      )
                    GROUP BY 1
                )
                SELECT
                    days."BucketStart" AT TIME ZONE 'UTC'
                        AS "BucketStartUtc",
                    COALESCE(aggregates."ReceiptCount", 0)::integer
                        AS "ReceiptCount",
                    COALESCE(aggregates."ReceivedQuantity", 0)::numeric
                        AS "ReceivedQuantity",
                    COALESCE(aggregates."ShipmentCount", 0)::integer
                        AS "ShipmentCount",
                    COALESCE(aggregates."ShippedQuantity", 0)::numeric
                        AS "ShippedQuantity"
                FROM days
                LEFT JOIN aggregates
                    ON aggregates."BucketStart" = days."BucketStart"
                ORDER BY days."BucketStart"
                """)
            .ToListAsync(cancellationToken);

        var buckets = rows
            .Select(row => new StockMovementTrendBucket(
                row.BucketStartUtc,
                row.ReceiptCount,
                row.ReceivedQuantity,
                row.ShipmentCount,
                row.ShippedQuantity))
            .ToArray();

        return new StockMovementTrendsOutput(
            filter.FromUtc,
            filter.ToUtc,
            buckets);
    }

    // Unmapped result type used by EF Core's Database.SqlQuery<T>().
    public sealed class StockMovementTrendSqlRow
    {
        public DateTimeOffset BucketStartUtc { get; set; }

        public int ReceiptCount { get; set; }

        public decimal ReceivedQuantity { get; set; }

        public int ShipmentCount { get; set; }

        public decimal ShippedQuantity { get; set; }
    }
}
