namespace ForgeStock.Application.Inventory;

public sealed class InventoryIdempotencyException : Exception
{
    public InventoryIdempotencyException(
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
