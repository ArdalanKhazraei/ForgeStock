
using System.Data;
using ForgeStock.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ForgeStock.Infrastructure.Operations;

public sealed class InventoryReconciliationChecker(
    ForgeStockDbContext db)
{
    private const int MaximumSamples = 10;

    public async Task<InventoryReconciliationReport> CheckAsync(
        CancellationToken cancellationToken)
    {
        // Both queries must observe the same database snapshot.
        // Otherwise, a concurrent stock operation could temporarily
        // appear as a discrepancy between the two queries.
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead,
                cancellationToken);

        var balances = await db.InventoryBalances
            .AsNoTracking()
            .Select(balance => new
            {
                balance.ProductId,
                balance.WarehouseId,
                balance.OnHandQuantity
            })
            .ToListAsync(cancellationToken);

        // Aggregate in PostgreSQL rather than loading movement history
        // into application memory.
        var movementTotals = await db.StockMovements
            .AsNoTracking()
            .GroupBy(movement => new
            {
                movement.ProductId,
                movement.WarehouseId
            })
            .Select(group => new
            {
                group.Key.ProductId,
                group.Key.WarehouseId,
                QuantityDeltaTotal = group.Sum(
                    movement => movement.QuantityDelta)
            })
            .ToListAsync(cancellationToken);

        var balanceByKey = balances.ToDictionary(
            balance => (balance.ProductId, balance.WarehouseId),
            balance => balance.OnHandQuantity);

        var movementsByKey = movementTotals.ToDictionary(
            movement => (
                movement.ProductId,
                movement.WarehouseId),
            movement => movement.QuantityDeltaTotal);

        // Include pairs present in either source. This detects both
        // incorrect balances and movement history with no balance row.
        var keys = balanceByKey.Keys
            .Concat(movementsByKey.Keys)
            .Distinct()
            .OrderBy(key => key.ProductId)
            .ThenBy(key => key.WarehouseId);

        var mismatchCount = 0;
        var samples = new List<InventoryReconciliationMismatch>();

        foreach (var key in keys)
        {
            var balanceQuantity =
                balanceByKey.GetValueOrDefault(key, 0m);

            var movementQuantity =
                movementsByKey.GetValueOrDefault(key, 0m);

            if (balanceQuantity == movementQuantity)
            {
                continue;
            }

            mismatchCount++;

            if (samples.Count < MaximumSamples)
            {
                samples.Add(new InventoryReconciliationMismatch(
                    key.ProductId,
                    key.WarehouseId,
                    balanceQuantity,
                    movementQuantity,
                    balanceQuantity - movementQuantity));
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return new InventoryReconciliationReport(
            mismatchCount,
            samples);
    }
}

public sealed record InventoryReconciliationReport(
    int MismatchCount,
    IReadOnlyList<InventoryReconciliationMismatch> Samples);

public sealed record InventoryReconciliationMismatch(
    Guid ProductId,
    Guid WarehouseId,
    decimal BalanceOnHandQuantity,
    decimal MovementQuantityTotal,
    decimal Difference);
