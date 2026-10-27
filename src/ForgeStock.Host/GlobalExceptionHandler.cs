
using System.Text.Json;
using ForgeStock.Api.Middleware;
using Microsoft.AspNetCore.Diagnostics;

namespace ForgeStock.Host;

public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId =
            httpContext.Items[CorrelationIdMiddleware.ItemKey]?.ToString();

        logger.LogError(
            exception,
            "Unhandled exception for {Method} {Path}. CorrelationId: {CorrelationId}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            correlationId);

        httpContext.Response.StatusCode =
            StatusCodes.Status500InternalServerError;

        httpContext.Response.ContentType = "application/problem+json";

        var problem = new
        {
            type = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
            title = "An unexpected error occurred.",
            status = StatusCodes.Status500InternalServerError,
            detail = "The request could not be completed.",
            correlationId
        };

        await JsonSerializer.SerializeAsync(
            httpContext.Response.Body,
            problem,
            cancellationToken: cancellationToken);

        return true;
    }
}
