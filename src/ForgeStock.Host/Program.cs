
using ForgeStock.Api;
using ForgeStock.Api.Middleware;
using ForgeStock.Host;
using ForgeStock.Host.Authentication;
using ForgeStock.Infrastructure;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Host.BackgroundJobs;
using ForgeStock.Infrastructure.Operations;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<
    InventoryReconciliationBackgroundService>();
builder.Services.AddForgeStockAuthentication(builder.Configuration);

var app = builder.Build();

// Must run before the exception handler so error responses and logs
// have the same correlation ID as the original request.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Liveness: confirms that the HTTP process is responding.
// It deliberately does not depend on PostgreSQL.
app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy"
}));

app.MapGet("/health/live", () => Results.Ok(new
{
    status = "healthy"
}));

// Readiness: verifies that the application can connect to PostgreSQL.
// Keep /health/database for compatibility with existing consumers.
app.MapGet("/health/ready", CheckDatabaseReadinessAsync);
app.MapGet("/health/database", CheckDatabaseReadinessAsync);

app.MapForgeStockEndpoints();

app.Run();

static async Task<IResult> CheckDatabaseReadinessAsync(
    ForgeStockDbContext db,
    ILogger<Program> logger,
    CancellationToken cancellationToken)
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync(
            cancellationToken);

        if (canConnect)
        {
            return Results.Ok(new
            {
                status = "healthy",
                database = "connected"
            });
        }

        logger.LogWarning(
            "Database readiness check returned false.");

        return Results.StatusCode(
            StatusCodes.Status503ServiceUnavailable);
    }
    catch (OperationCanceledException)
        when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception exception)
    {
        // Log the details on the server, but don't disclose them in
        // the readiness response.
        logger.LogWarning(
            exception,
            "Database readiness check failed.");

        return Results.StatusCode(
            StatusCodes.Status503ServiceUnavailable);
    }
}

app.MapGet(
    "/health/reconciliation",
    (InventoryReconciliationStatus reconciliationStatus) =>
    {
        var snapshot = reconciliationStatus.GetSnapshot();

        var healthStatus = snapshot.LastExecutionSucceeded switch
        {
            null => "not-run",
            false => "failed",
            true when snapshot.LastMismatchCount > 0 => "degraded",
            true => "healthy"
        };

        var statusCode = healthStatus == "healthy"
            ? StatusCodes.Status200OK
            : StatusCodes.Status503ServiceUnavailable;

        return Results.Json(
            new
            {
                status = healthStatus,
                lastStartedAtUtc = snapshot.LastStartedAtUtc,
                lastCompletedAtUtc = snapshot.LastCompletedAtUtc,
                lastExecutionSucceeded = snapshot.LastExecutionSucceeded,
                lastMismatchCount = snapshot.LastMismatchCount,
                consecutiveFailures = snapshot.ConsecutiveFailures,
                lastErrorAtUtc = snapshot.LastErrorAtUtc
            },
            statusCode: statusCode);
    });

public partial class Program
{
}
