
namespace ForgeStock.Infrastructure.Operations;

public sealed class InventoryReconciliationStatus
{
    private readonly object _sync = new();

    private InventoryReconciliationStatusSnapshot _snapshot = new(
        LastStartedAtUtc: null,
        LastCompletedAtUtc: null,
        LastExecutionSucceeded: null,
        LastMismatchCount: null,
        ConsecutiveFailures: 0,
        LastErrorAtUtc: null);

    public InventoryReconciliationStatusSnapshot GetSnapshot()
    {
        lock (_sync)
        {
            return _snapshot;
        }
    }

    public void MarkStarted(DateTimeOffset startedAtUtc)
    {
        lock (_sync)
        {
            _snapshot = _snapshot with
            {
                LastStartedAtUtc = startedAtUtc
            };
        }
    }

    public void MarkCompleted(
        DateTimeOffset completedAtUtc,
        int mismatchCount)
    {
        lock (_sync)
        {
            _snapshot = _snapshot with
            {
                LastCompletedAtUtc = completedAtUtc,
                LastExecutionSucceeded = true,
                LastMismatchCount = mismatchCount,
                ConsecutiveFailures = 0
            };
        }
    }

    public void MarkFailed(DateTimeOffset failedAtUtc)
    {
        lock (_sync)
        {
            _snapshot = _snapshot with
            {
                LastCompletedAtUtc = failedAtUtc,
                LastExecutionSucceeded = false,
                LastMismatchCount = null,
                ConsecutiveFailures = _snapshot.ConsecutiveFailures + 1,
                LastErrorAtUtc = failedAtUtc
            };
        }
    }
}

public sealed record InventoryReconciliationStatusSnapshot(
    DateTimeOffset? LastStartedAtUtc,
    DateTimeOffset? LastCompletedAtUtc,
    bool? LastExecutionSucceeded,
    int? LastMismatchCount,
    int ConsecutiveFailures,
    DateTimeOffset? LastErrorAtUtc);
