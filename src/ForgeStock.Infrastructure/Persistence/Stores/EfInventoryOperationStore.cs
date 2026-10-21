using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.EntityFrameworkCore;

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

            throw new InventoryConcurrencyException(
                "The inventory balance was changed by another operation. "
                + "Reload the inventory and try again.",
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
    }
}