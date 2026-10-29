using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Text.Json;
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ForgeStock.IntegrationTests;

public sealed class StockReservationEndpointTests
{
    [Fact]
    public async Task ListHistory_AppliesFiltersAndReturnsPagedResult()
    {
        using var factory = new StockReservationApiFactory();
        using var client = factory.CreateClient();

        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        factory.HistoryStore.Add(
            CreateReservation(
                productId,
                warehouseId,
                4m,
                "ORDER-100",
                StockReservationStatus.Active,
                DateTimeOffset.Parse("2026-10-24T10:00:00Z"),
                completedAtUtc: null));

        factory.HistoryStore.Add(
            CreateReservation(
                productId,
                warehouseId,
                2m,
                "ORDER-100",
                StockReservationStatus.Fulfilled,
                DateTimeOffset.Parse("2026-10-24T11:00:00Z"),
                DateTimeOffset.Parse("2026-10-24T11:30:00Z")));

        factory.HistoryStore.Add(
            CreateReservation(
                productId,
                warehouseId,
                3m,
                "ORDER-200",
                StockReservationStatus.Cancelled,
                DateTimeOffset.Parse("2026-10-24T12:00:00Z"),
                DateTimeOffset.Parse("2026-10-24T12:30:00Z")));

        factory.HistoryStore.Add(
            CreateReservation(
                Guid.NewGuid(),
                warehouseId,
                5m,
                "ORDER-100",
                StockReservationStatus.Fulfilled,
                DateTimeOffset.Parse("2026-10-24T13:00:00Z"),
                DateTimeOffset.Parse("2026-10-24T13:30:00Z")));

        var requestUri =
            "/api/inventory/reservations"
            + $"?productId={productId}"
            + $"&warehouseId={warehouseId}"
            + "&reference=ORDER-100"
            + "&status=Fulfilled"
            + $"&createdFromUtc={Uri.EscapeDataString("2026-10-24T09:00:00Z")}"
            + $"&createdToUtc={Uri.EscapeDataString("2026-10-24T12:00:00Z")}"
            + $"&completedFromUtc={Uri.EscapeDataString("2026-10-24T11:00:00Z")}"
            + $"&completedToUtc={Uri.EscapeDataString("2026-10-24T12:00:00Z")}"
            + "&page=1&pageSize=1";

        var response = await client.GetAsync(requestUri);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;
        var items = root.GetProperty("items").EnumerateArray().ToArray();

        Assert.Single(items);
        Assert.Equal(
            productId,
            items[0].GetProperty("productId").GetGuid());
        Assert.Equal(
            warehouseId,
            items[0].GetProperty("warehouseId").GetGuid());
        Assert.Equal(
            "ORDER-100",
            items[0].GetProperty("reference").GetString());
        Assert.Equal(
            (int)StockReservationStatus.Fulfilled,
            items[0].GetProperty("status").GetInt32());
        Assert.Equal(
            2m,
            items[0].GetProperty("quantity").GetDecimal());
        Assert.NotEqual(
            JsonValueKind.Null,
            items[0].GetProperty("completedAtUtc").ValueKind);

        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(1, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, root.GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("/api/inventory/reservations?page=0", "page")]
    [InlineData("/api/inventory/reservations?pageSize=101", "pageSize")]
    [InlineData("/api/inventory/reservations?status=Unknown", "status")]
    [InlineData(
        "/api/inventory/reservations?createdFromUtc=2026-10-25T00%3A00%3A00Z&createdToUtc=2026-10-24T00%3A00%3A00Z",
        "createdFromUtc")]
    [InlineData(
        "/api/inventory/reservations?completedFromUtc=2026-10-25T00%3A00%3A00Z&completedToUtc=2026-10-24T00%3A00%3A00Z",
        "completedFromUtc")]
    public async Task ListHistory_WithInvalidParameters_ReturnsValidationProblem(
        string requestUri,
        string expectedErrorKey)
    {
        using var factory = new StockReservationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(requestUri);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.True(
            root.GetProperty("errors")
                .TryGetProperty(expectedErrorKey, out _));
    }

    [Fact]
    public async Task ListHistory_WhenNoReservationsMatch_ReturnsEmptyPage()
    {
        using var factory = new StockReservationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/reservations?page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Empty(root.GetProperty("items").EnumerateArray());
        Assert.Equal(0, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, root.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task GetStockReservations_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new StockReservationApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/reservations");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    private static StockReservationHistoryItem CreateReservation(
        Guid productId,
        Guid warehouseId,
        decimal quantity,
        string reference,
        StockReservationStatus status,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? completedAtUtc)
    {
        return new StockReservationHistoryItem(
            Guid.NewGuid(),
            productId,
            warehouseId,
            quantity,
            reference,
            status,
            createdAtUtc,
            completedAtUtc);
    }
}

public sealed class StockReservationApiFactory : WebApplicationFactory<Program>
{
    public TestStockReservationHistoryReadStore HistoryStore { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Host=localhost;Database=forgestock_test;Username=test;Password=test",
                });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IStockReservationHistoryReadStore>();

            services.AddSingleton<IStockReservationHistoryReadStore>(
                HistoryStore);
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

public sealed class TestStockReservationHistoryReadStore
    : IStockReservationHistoryReadStore
{
    private readonly List<StockReservationHistoryItem> _items = [];

    public void Add(StockReservationHistoryItem item)
    {
        _items.Add(item);
    }

    public Task<PagedResult<StockReservationHistoryItem>> ListAsync(
        StockReservationHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        IEnumerable<StockReservationHistoryItem> query = _items;

        if (filter.ProductId.HasValue)
        {
            query = query.Where(
                item => item.ProductId == filter.ProductId.Value);
        }

        if (filter.WarehouseId.HasValue)
        {
            query = query.Where(
                item => item.WarehouseId == filter.WarehouseId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Reference))
        {
            var reference = filter.Reference.Trim();

            query = query.Where(
                item => item.Reference == reference);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(
                item => item.Status == filter.Status.Value);
        }

        if (filter.CreatedFromUtc.HasValue)
        {
            query = query.Where(
                item => item.CreatedAtUtc >= filter.CreatedFromUtc.Value);
        }

        if (filter.CreatedToUtc.HasValue)
        {
            query = query.Where(
                item => item.CreatedAtUtc <= filter.CreatedToUtc.Value);
        }

        if (filter.CompletedFromUtc.HasValue)
        {
            query = query.Where(
                item => item.CompletedAtUtc.HasValue
                    && item.CompletedAtUtc.Value >= filter.CompletedFromUtc.Value);
        }

        if (filter.CompletedToUtc.HasValue)
        {
            query = query.Where(
                item => item.CompletedAtUtc.HasValue
                    && item.CompletedAtUtc.Value <= filter.CompletedToUtc.Value);
        }

        var ordered = query
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .ToArray();

        var totalCount = ordered.Length;

        var items = ordered
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToArray();

        return Task.FromResult(
            new PagedResult<StockReservationHistoryItem>(
                items,
                filter.Page,
                filter.PageSize,
                totalCount));
    }
}
