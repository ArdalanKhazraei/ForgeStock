
using ForgeStock.Infrastructure.Operations;

namespace ForgeStock.IntegrationTests;

public sealed class InventoryReconciliationStatusTests
{
    [Fact]
    public void NewStatus_HasNotRunYet()
    {
        var status = new InventoryReconciliationStatus();

        var snapshot = status.GetSnapshot();

        Assert.Null(snapshot.LastStartedAtUtc);
        Assert.Null(snapshot.LastCompletedAtUtc);
        Assert.Null(snapshot.LastExecutionSucceeded);
        Assert.Null(snapshot.LastMismatchCount);
        Assert.Equal(0, snapshot.ConsecutiveFailures);
        Assert.Null(snapshot.LastErrorAtUtc);
    }

    [Fact]
    public void MarkCompleted_RecordsResultAndResetsFailureCount()
    {
        var status = new InventoryReconciliationStatus();
        var started = DateTimeOffset.UtcNow;
        var completed = started.AddSeconds(2);

        status.MarkFailed(started);
        status.MarkStarted(completed.AddSeconds(1));
        status.MarkCompleted(completed.AddSeconds(2), mismatchCount: 0);

        var snapshot = status.GetSnapshot();

        Assert.Equal(completed.AddSeconds(1), snapshot.LastStartedAtUtc);
        Assert.Equal(completed.AddSeconds(2), snapshot.LastCompletedAtUtc);
        Assert.True(snapshot.LastExecutionSucceeded);
        Assert.Equal(0, snapshot.LastMismatchCount);
        Assert.Equal(0, snapshot.ConsecutiveFailures);
    }

    [Fact]
    public void MarkCompleted_WithDiscrepancies_RecordsMismatchCount()
    {
        var status = new InventoryReconciliationStatus();
        var completed = DateTimeOffset.UtcNow;

        status.MarkStarted(completed.AddSeconds(-1));
        status.MarkCompleted(completed, mismatchCount: 3);

        var snapshot = status.GetSnapshot();

        Assert.True(snapshot.LastExecutionSucceeded);
        Assert.Equal(3, snapshot.LastMismatchCount);
        Assert.Equal(0, snapshot.ConsecutiveFailures);
    }

    [Fact]
    public void ConsecutiveFailures_AreCounted()
    {
        var status = new InventoryReconciliationStatus();
        var firstFailure = DateTimeOffset.UtcNow;
        var secondFailure = firstFailure.AddSeconds(1);

        status.MarkStarted(firstFailure.AddSeconds(-1));
        status.MarkFailed(firstFailure);

        status.MarkStarted(secondFailure.AddSeconds(-1));
        status.MarkFailed(secondFailure);

        var snapshot = status.GetSnapshot();

        Assert.False(snapshot.LastExecutionSucceeded);
        Assert.Null(snapshot.LastMismatchCount);
        Assert.Equal(2, snapshot.ConsecutiveFailures);
        Assert.Equal(secondFailure, snapshot.LastErrorAtUtc);
    }

    [Fact]
    public async Task ConcurrentReadsAndWrites_DoNotThrow()
    {
        var status = new InventoryReconciliationStatus();

        var writers = Enumerable.Range(0, 4)
            .Select(worker => Task.Run(() =>
            {
                for (var i = 0; i < 500; i++)
                {
                    var timestamp = DateTimeOffset.UtcNow;

                    status.MarkStarted(timestamp);

                    if ((worker + i) % 2 == 0)
                    {
                        status.MarkCompleted(timestamp, 0);
                    }
                    else
                    {
                        status.MarkFailed(timestamp);
                    }
                }
            }));

        var reader = Task.Run(() =>
        {
            for (var i = 0; i < 2_000; i++)
            {
                var snapshot = status.GetSnapshot();

                Assert.True(snapshot.ConsecutiveFailures >= 0);
            }
        });

        await Task.WhenAll(writers.Append(reader));
    }
}
