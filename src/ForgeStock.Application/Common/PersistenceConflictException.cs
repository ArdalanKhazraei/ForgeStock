namespace ForgeStock.Application.Common;

public sealed class PersistenceConflictException(
    string message,
    Exception? innerException = null)
    : Exception(message, innerException)
{
}
