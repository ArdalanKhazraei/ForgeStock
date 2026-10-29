using ForgeStock.Application.Inventory;
using ForgeStock.Infrastructure.Persistence.Entities;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ForgeStock.Infrastructure.Persistence.Stores;

public sealed class EfInventoryOperationStore(
    ForgeStockDbContext db) : IInventoryOperationStore
{
    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<IInventoryOperationSession, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var session = new EfInventoryOperationSession(db);

            var result = await operation(session, cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return result;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();

            throw new InventoryConcurrencyException(
                "The inventory balance was changed by another operation. "
                + "Reload the inventory and try again.",
                exception);
        }
        catch (DbUpdateException exception)
            when (IsInventoryBalanceUniqueViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();

            throw new InventoryConcurrencyException(
                "The inventory balance was created by another operation. "
                + "Reload the inventory and try again.",
                exception);
        }
        catch (DbUpdateException exception)
            when (IsIdempotencyKeyViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();

            throw new InventoryIdempotencyException(
                "This operation ID has already been claimed by another request.",
                exception);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private sealed class EfInventoryOperationSession(
        ForgeStockDbContext db) : IInventoryOperationSession
    {
        public Task<Product?> GetProductAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            db.Products.FirstOrDefaultAsync(
                product => product.Id == id,
                cancellationToken);

        public Task<Warehouse?> GetWarehouseAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            db.Warehouses.FirstOrDefaultAsync(
                warehouse => warehouse.Id == id,
                cancellationToken);

        public Task<InventoryBalance?> GetBalanceAsync(
            Guid productId,
            Guid warehouseId,
            CancellationToken cancellationToken) =>
            db.InventoryBalances.FirstOrDefaultAsync(
                balance =>
                    balance.ProductId == productId
                    && balance.WarehouseId == warehouseId,
                cancellationToken);

        public void AddBalance(InventoryBalance balance) =>
            db.InventoryBalances.Add(balance);

        public void AddMovement(StockMovement movement) =>
            db.StockMovements.Add(movement);

        public async Task SaveChangesAsync(
            CancellationToken cancellationToken) =>
            await db.SaveChangesAsync(cancellationToken);

        public Task<StockReservation?> GetReservationAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            db.StockReservations.FirstOrDefaultAsync(
                reservation => reservation.Id == id,
                cancellationToken);

        public void AddReservation(StockReservation reservation) =>
            db.StockReservations.Add(reservation);

        public async Task<InventoryOperationKey?> GetOperationKeyAsync(
            Guid operationId,
            CancellationToken cancellationToken)
        {
            var record = await db.StockOperationIdempotencyRecords
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    item => item.OperationId == operationId,
                    cancellationToken);

            return record is null
                ? null
                : new InventoryOperationKey(
                    record.OperationId,
                    record.ProductId,
                    record.WarehouseId,
                    record.Type,
                    record.QuantityDelta,
                    record.Reference,
                    record.RelatedWarehouseId);
        }

        public Task<StockMovement?> GetMovementByOperationIdAsync(
            Guid operationId,
            CancellationToken cancellationToken) =>
            db.StockMovements
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    movement =>
                        movement.OperationId == operationId
                        && movement.Type != StockMovementType.TransferIn
                        && movement.Type != StockMovementType.TransferOut,
                    cancellationToken);

        public void AddOperationKey(InventoryOperationKey key) =>
            db.StockOperationIdempotencyRecords.Add(
                new StockOperationIdempotencyRecord(
                    key.OperationId,
                    key.ProductId,
                    key.WarehouseId,
                    key.RelatedWarehouseId,
                    key.Type,
                    key.QuantityDelta,
                    key.Reference));

        public async Task<IReadOnlyList<StockMovement>>
            GetTransferMovementsAsync(
                Guid operationId,
                CancellationToken cancellationToken)
        {
            return await db.StockMovements
                .AsNoTracking()
                .Where(movement =>
                    movement.OperationId == operationId
                    && (movement.Type == StockMovementType.TransferIn
                        || movement.Type == StockMovementType.TransferOut))
                .ToListAsync(cancellationToken);
        }
    }

    private static bool IsInventoryBalanceUniqueViolation(
        DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ux_inventory_balances_product_warehouse"
        };
    }

    private static bool IsIdempotencyKeyViolation(
        DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "pk_stock_operation_idempotency"
        };
}
