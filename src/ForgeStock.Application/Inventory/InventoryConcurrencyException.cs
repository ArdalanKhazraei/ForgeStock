
namespace ForgeStock.Application.Inventory;

/// <summary>
/// Indicates that an inventory operation conflicted with a concurrent update.
/// </summary>
public sealed class InventoryConcurrencyException : Exception
{
    public InventoryConcurrencyException(
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
