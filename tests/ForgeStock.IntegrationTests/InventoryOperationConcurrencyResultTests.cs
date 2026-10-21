
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryOperationConcurrencyResultTests
{
    [Fact]
    public async Task ShipAsync_WhenConcurrencyConflictOccurs_ReturnsConflict()
    {
        var service = new InventoryOperationService(
            new ConflictingInventoryOperationStore());

        var result = await service.ShipAsync(
            new ShipStockInput(
                Guid.NewGuid(),
                Guid.NewGuid(),
                1m,
                "CONCURRENCY-CONFLICT-TEST"));

        Assert.False(result.IsSuccess);
        Assert.Equal(UseCaseStatus.Conflict, result.Status);
        Assert.Contains("changed by another operation", result.Error);
    }

    private sealed class ConflictingInventoryOperationStore
        : IInventoryOperationStore
    {
        public Task<T> ExecuteInTransactionAsync<T>(
            Func<IInventoryOperationSession, CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken)
        {
            throw new InventoryConcurrencyException(
                "The inventory balance was changed by another operation. "
                + "Reload the inventory and try again.");
        }
    }
}
