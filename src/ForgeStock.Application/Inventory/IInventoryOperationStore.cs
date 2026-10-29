using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Inventory;

public interface IInventoryOperationStore
{
    Task<T> ExecuteInTransactionAsync<T>(
        Func<IInventoryOperationSession, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken);
}

public interface IInventoryOperationSession
{
    Task<Product?> GetProductAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<Warehouse?> GetWarehouseAsync(
        Guid id,
        CancellationToken cancellationToken);

    Task<InventoryBalance?> GetBalanceAsync(
        Guid productId,
        Guid warehouseId,
        CancellationToken cancellationToken);

    void AddBalance(InventoryBalance balance);

    void AddMovement(StockMovement movement);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<StockReservation?> GetReservationAsync(
    Guid id,
    CancellationToken cancellationToken);

    void AddReservation(StockReservation reservation);

    Task<InventoryOperationKey?> GetOperationKeyAsync(
        Guid operationId,
        CancellationToken cancellationToken);

    Task<StockMovement?> GetMovementByOperationIdAsync(
        Guid operationId,
        CancellationToken cancellationToken);

    void AddOperationKey(InventoryOperationKey key);

    Task<IReadOnlyList<StockMovement>> GetTransferMovementsAsync(
        Guid operationId,
        CancellationToken cancellationToken);
}
