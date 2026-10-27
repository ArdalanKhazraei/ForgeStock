
using ForgeStock.Infrastructure.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ForgeStock.Host.BackgroundJobs;

public sealed class InventoryReconciliationBackgroundService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<InventoryReconciliationBackgroundService> logger)
    : BackgroundService
{
    private readonly TimeSpan _interval = GetInterval(configuration);

    private static TimeSpan GetInterval(IConfiguration configuration)
    {
        var interval = configuration.GetValue<TimeSpan>(
            "BackgroundJobs:InventoryReconciliationInterval",
            TimeSpan.FromHours(1));

        if (interval < TimeSpan.FromMinutes(1))
        {
            throw new InvalidOperationException(
                "BackgroundJobs:InventoryReconciliationInterval " +
                "must be at least one minute.");
        }

        return interval;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Inventory reconciliation worker started. " +
            "Interval: {Interval}",
            _interval);

        // Use a fixed delay after each run. The worker waits before
        // its first run and never overlaps its own executions.
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(_interval, stoppingToken);

            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            // DbContext is scoped; create a fresh scope for every run.
            await using var scope = scopeFactory.CreateAsyncScope();

            var checker = scope.ServiceProvider
                .GetRequiredService<InventoryReconciliationChecker>();

            var report = await checker.CheckAsync(stoppingToken);

            if (report.MismatchCount == 0)
            {
                logger.LogInformation(
                    "Inventory reconciliation completed. " +
                    "No discrepancies found.");

                return;
            }

            logger.LogWarning(
                "Inventory reconciliation found {MismatchCount} " +
                "discrepancies. Sample mismatches: {@MismatchSamples}",
                report.MismatchCount,
                report.Samples);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // A failed run does not terminate the hosted service.
            // It will retry at the next scheduled interval.
            logger.LogError(
                exception,
                "Inventory reconciliation failed. " +
                "The next attempt will occur after {Interval}.",
                _interval);
        }
    }
}
