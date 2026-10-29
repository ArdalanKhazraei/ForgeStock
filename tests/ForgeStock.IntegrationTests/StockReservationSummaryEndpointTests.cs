using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace ForgeStock.IntegrationTests;

public sealed class StockReservationSummaryEndpointTests
{
    [Fact]
    public async Task GetSummary_WithValidFilters_ReturnsSummary()
    {
        using var factory = new StockReservationSummaryApiFactory();
        using var client = factory.CreateClient();

        var fromUtc = DateTimeOffset.Parse("2026-10-01T00:00:00Z");
        var toUtc = DateTimeOffset.Parse("2026-10-26T23:59:59Z");
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        factory.SummaryStore.Result = new StockReservationSummaryOutput(
            fromUtc,
            toUtc,
            TotalReservationCount: 2,
            TotalQuantity: 7m,
            ByStatus:
            [
                new StockReservationStatusSummary(
                    StockReservationStatus.Active,
                    1,
                    2m),
                new StockReservationStatusSummary(
                    StockReservationStatus.Fulfilled,
                    1,
                    5m)
            ]);

        var response = await client.GetAsync(
            "/api/inventory/reports/reservations/summary"
            + $"?fromUtc={Uri.EscapeDataString(fromUtc.ToString("O"))}"
            + $"&toUtc={Uri.EscapeDataString(toUtc.ToString("O"))}"
            + $"&productId={productId}"
            + $"&warehouseId={warehouseId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.NotNull(factory.SummaryStore.LastFilter);
        Assert.Equal(fromUtc, factory.SummaryStore.LastFilter.FromUtc);
        Assert.Equal(toUtc, factory.SummaryStore.LastFilter.ToUtc);
        Assert.Equal(productId, factory.SummaryStore.LastFilter.ProductId);
        Assert.Equal(warehouseId, factory.SummaryStore.LastFilter.WarehouseId);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal(
            2,
            root.GetProperty("totalReservationCount").GetInt32());

        Assert.Equal(
            7m,
            root.GetProperty("totalQuantity").GetDecimal());

        var byStatus = root.GetProperty("byStatus").EnumerateArray().ToArray();

        Assert.Equal(2, byStatus.Length);
    }

    [Theory]
    [InlineData(
        "/api/inventory/reports/reservations/summary?toUtc=2026-10-26T00%3A00%3A00Z",
        "fromUtc")]
    [InlineData(
        "/api/inventory/reports/reservations/summary?fromUtc=2026-10-01T00%3A00%3A00Z",
        "toUtc")]
    [InlineData(
        "/api/inventory/reports/reservations/summary?fromUtc=2026-10-26T00%3A00%3A00Z&toUtc=2026-10-01T00%3A00%3A00Z",
        "fromUtc")]
    [InlineData(
        "/api/inventory/reports/reservations/summary?fromUtc=2026-10-01T00%3A00%3A00Z&toUtc=2026-10-26T00%3A00%3A00Z&productId=00000000-0000-0000-0000-000000000000",
        "productId")]
    [InlineData(
        "/api/inventory/reports/reservations/summary?fromUtc=2026-10-01T00%3A00%3A00Z&toUtc=2026-10-26T00%3A00%3A00Z&warehouseId=00000000-0000-0000-0000-000000000000",
        "warehouseId")]
    public async Task GetSummary_WithInvalidParameters_ReturnsValidationProblem(
        string requestUri,
        string expectedErrorKey)
    {
        using var factory = new StockReservationSummaryApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(requestUri);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.True(
            document.RootElement
                .GetProperty("errors")
                .TryGetProperty(expectedErrorKey, out _));
    }

    [Fact]
    public async Task GetSummary_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new StockReservationSummaryApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/reports/reservations/summary"
            + "?fromUtc=2026-10-01T00:00:00Z"
            + "&toUtc=2026-10-26T23:59:59Z");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}

public sealed class StockReservationSummaryApiFactory
    : WebApplicationFactory<Program>
{
    public TestStockReservationSummaryReadStore SummaryStore { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Host=localhost;Database=forgestock_test;Username=test;Password=test",
                    ["Authentication:Jwt:Issuer"] = "ForgeStock.Tests",
                    ["Authentication:Jwt:Audience"] = "ForgeStock.Api.Tests",
                    ["Authentication:Jwt:SigningKey"] =
                        "integration-test-signing-key-at-least-32-bytes-long"
                });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IStockReservationSummaryReadStore>();

            services.AddSingleton<IStockReservationSummaryReadStore>(
                SummaryStore);
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateTestToken());
    }

    private static string CreateTestToken()
    {
        const string issuer = "ForgeStock.Tests";
        const string audience = "ForgeStock.Api.Tests";
        const string signingKey =
            "integration-test-signing-key-at-least-32-bytes-long";

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(signingKey));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, "integration-test-user")
            ],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class TestStockReservationSummaryReadStore
    : IStockReservationSummaryReadStore
{
    public StockReservationSummaryOutput Result { get; set; } =
        new(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow,
            0,
            0m,
            []);

    public StockReservationSummaryFilter? LastFilter { get; private set; }

    public Task<StockReservationSummaryOutput> GetAsync(
        StockReservationSummaryFilter filter,
        CancellationToken cancellationToken)
    {
        LastFilter = filter;
        return Task.FromResult(Result);
    }
}
