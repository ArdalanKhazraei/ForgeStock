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

public sealed class StockMovementEndpointTests
{
    [Fact]
    public async Task ListHistory_AppliesFiltersAndReturnsPagedResult()
    {
        using var factory = new StockMovementApiFactory();
        using var client = factory.CreateClient();

        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        factory.HistoryStore.Add(
            CreateMovement(
                productId,
                warehouseId,
                StockMovementType.Receipt,
                5m,
                "PO-100",
                operationId,
                DateTimeOffset.Parse("2026-10-24T10:00:00Z")));

        factory.HistoryStore.Add(
            CreateMovement(
                productId,
                warehouseId,
                StockMovementType.Receipt,
                8m,
                "PO-100",
                operationId,
                DateTimeOffset.Parse("2026-10-24T11:00:00Z")));

        factory.HistoryStore.Add(
            CreateMovement(
                productId,
                warehouseId,
                StockMovementType.Shipment,
                -2m,
                "SO-200",
                Guid.NewGuid(),
                DateTimeOffset.Parse("2026-10-24T12:00:00Z")));

        factory.HistoryStore.Add(
            CreateMovement(
                Guid.NewGuid(),
                warehouseId,
                StockMovementType.Receipt,
                3m,
                "PO-100",
                operationId,
                DateTimeOffset.Parse("2026-10-24T13:00:00Z")));

        var requestUri =
            "/api/inventory/movements"
            + $"?productId={productId}"
            + $"&warehouseId={warehouseId}"
            + "&type=Receipt"
            + "&reference=PO-100"
            + $"&operationId={operationId}"
            + $"&occurredFromUtc={Uri.EscapeDataString("2026-10-24T09:00:00Z")}"
            + $"&occurredToUtc={Uri.EscapeDataString("2026-10-24T12:00:00Z")}"
            + "&page=2&pageSize=1";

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
            "PO-100",
            items[0].GetProperty("reference").GetString());
        Assert.Equal(5m, items[0].GetProperty("quantityDelta").GetDecimal());

        Assert.Equal(2, root.GetProperty("page").GetInt32());
        Assert.Equal(1, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, root.GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("/api/inventory/movements?page=0", "page")]
    [InlineData("/api/inventory/movements?pageSize=101", "pageSize")]
    [InlineData("/api/inventory/movements?type=NotARealType", "type")]
    [InlineData(
        "/api/inventory/movements?occurredFromUtc=2026-10-25T00%3A00%3A00Z&occurredToUtc=2026-10-24T00%3A00%3A00Z",
        "occurredFromUtc")]
    public async Task ListHistory_WithInvalidParameters_ReturnsValidationProblem(
        string requestUri,
        string expectedErrorKey)
    {
        using var factory = new StockMovementApiFactory();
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
    public async Task ListHistory_WhenNoRecordsMatch_ReturnsEmptyPage()
    {
        using var factory = new StockMovementApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/movements?page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Empty(root.GetProperty("items").EnumerateArray());
        Assert.Equal(0, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, root.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task GetStockMovements_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new StockMovementApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(
            "/api/inventory/movements");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    private static StockMovementHistoryItem CreateMovement(
        Guid productId,
        Guid warehouseId,
        StockMovementType type,
        decimal quantityDelta,
        string reference,
        Guid operationId,
        DateTimeOffset occurredAtUtc)
    {
        return new StockMovementHistoryItem(
            Guid.NewGuid(),
            productId,
            warehouseId,
            type,
            quantityDelta,
            reference,
            operationId,
            RelatedWarehouseId: null,
            occurredAtUtc,
            ActorId: null);
    }
}

public sealed class StockMovementApiFactory : WebApplicationFactory<Program>
{
    public TestStockMovementHistoryReadStore HistoryStore { get; } = new();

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
            services.RemoveAll<IStockMovementHistoryReadStore>();

            services.AddSingleton<IStockMovementHistoryReadStore>(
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

public sealed class TestStockMovementHistoryReadStore
    : IStockMovementHistoryReadStore
{
    private readonly List<StockMovementHistoryItem> _items = [];

    public void Add(StockMovementHistoryItem item)
    {
        _items.Add(item);
    }

    public Task<PagedResult<StockMovementHistoryItem>> ListAsync(
        StockMovementHistoryFilter filter,
        CancellationToken cancellationToken)
    {
        IEnumerable<StockMovementHistoryItem> query = _items;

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

        if (filter.Type.HasValue)
        {
            query = query.Where(
                item => item.Type == filter.Type.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Reference))
        {
            var reference = filter.Reference.Trim();

            query = query.Where(
                item => item.Reference == reference);
        }

        if (filter.OperationId.HasValue)
        {
            query = query.Where(
                item => item.OperationId == filter.OperationId.Value);
        }

        if (filter.OccurredFromUtc.HasValue)
        {
            query = query.Where(
                item => item.OccurredAtUtc >= filter.OccurredFromUtc.Value);
        }

        if (filter.OccurredToUtc.HasValue)
        {
            query = query.Where(
                item => item.OccurredAtUtc <= filter.OccurredToUtc.Value);
        }

        var ordered = query
            .OrderByDescending(item => item.OccurredAtUtc)
            .ThenByDescending(item => item.Id)
            .ToArray();

        var totalCount = ordered.Length;

        var items = ordered
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToArray();

        return Task.FromResult(
            new PagedResult<StockMovementHistoryItem>(
                items,
                filter.Page,
                filter.PageSize,
                totalCount));
    }
}
