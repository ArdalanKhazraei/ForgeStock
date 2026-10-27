
using System.Text.Json;
using ForgeStock.Api.Middleware;
using ForgeStock.Host;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using System.Net;

namespace ForgeStock.IntegrationTests;

public sealed class OperationalVisibilityTests
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/health/live")]
    public async Task Liveness_ReturnsHealthyWithoutDatabaseAccess(
        string path)
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(
            response.Headers.Contains("X-Correlation-ID"));
    }

    [Fact]
    public async Task Request_WithValidCorrelationId_EchoesItInResponse()
    {
        const string expectedId = "ops-test-1234";

        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            "X-Correlation-ID",
            expectedId);

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            expectedId,
            Assert.Single(
                response.Headers.GetValues("X-Correlation-ID")));
    }

    [Fact]
    public async Task Request_WithoutCorrelationId_GeneratesOne()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var correlationId = Assert.Single(
            response.Headers.GetValues("X-Correlation-ID"));

        Assert.False(string.IsNullOrWhiteSpace(correlationId));
        Assert.Equal(32, correlationId.Length);
        Assert.True(Guid.TryParseExact(correlationId, "N", out _));
    }

    [Fact]
    public async Task Request_WithOverlongCorrelationId_GeneratesNewOne()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Add(
            "X-Correlation-ID",
            new string('a', 129));

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var correlationId = Assert.Single(
            response.Headers.GetValues("X-Correlation-ID"));

        Assert.NotEqual(new string('a', 129), correlationId);
        Assert.Equal(32, correlationId.Length);
        Assert.True(Guid.TryParseExact(correlationId, "N", out _));
    }

    [Fact]
    public async Task ExceptionHandler_ReturnsSafeProblemWithCorrelationId()
    {
        const string correlationId = "ops-error-test";
        const string sensitiveMessage = "Sensitive database details";

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Items[CorrelationIdMiddleware.ItemKey] = correlationId;

        var handler = new GlobalExceptionHandler(
            NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException(sensitiveMessage),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(
            StatusCodes.Status500InternalServerError,
            context.Response.StatusCode);

        context.Response.Body.Position = 0;

        using var document = await JsonDocument.ParseAsync(
            context.Response.Body);

        var root = document.RootElement;

        Assert.Equal(
            "An unexpected error occurred.",
            root.GetProperty("title").GetString());

        Assert.Equal(
            "The request could not be completed.",
            root.GetProperty("detail").GetString());

        Assert.Equal(
            correlationId,
            root.GetProperty("correlationId").GetString());

        Assert.DoesNotContain(
            sensitiveMessage,
            await ReadResponseBodyAsync(context.Response.Body));
    }

    private static async Task<string> ReadResponseBodyAsync(Stream body)
    {
        body.Position = 0;

        using var reader = new StreamReader(
            body,
            leaveOpen: true);

        return await reader.ReadToEndAsync();
    }
}
