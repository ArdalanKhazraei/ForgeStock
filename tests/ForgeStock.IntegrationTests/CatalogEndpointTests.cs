using System.Text.Json;
using System.Net;
using System.Net.Http.Json;
using ForgeStock.Application.Products;
using ForgeStock.Application.Warehouses;
using ForgeStock.Application.Common;
using ForgeStock.Api.Products;
using ForgeStock.Api.Warehouses;
using ForgeStock.Domain.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ForgeStock.IntegrationTests;

public sealed class CatalogEndpointTests
{
    [Fact]
    public async Task CreateProduct_ReturnsCreated_AndCanBeRetrieved()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "sku-100", name = "Steel bolt" });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content
            .ReadFromJsonAsync<ProductResponse>();

        Assert.NotNull(created);
        Assert.Equal("SKU-100", created.Sku);
        Assert.Equal("Steel bolt", created.Name);

        var getResponse = await client.GetAsync(
            $"/api/products/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var retrieved = await getResponse.Content
            .ReadFromJsonAsync<ProductResponse>();

        Assert.NotNull(retrieved);
        Assert.Equal(created.Id, retrieved.Id);
    }

    [Fact]
    public async Task CreateProduct_WithDuplicateSku_ReturnsConflict()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "sku-100", name = "First" });

        var second = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-100", name = "Second" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        await AssertProblemDetailsAsync(
            second,
            HttpStatusCode.Conflict,
            "Conflict");
    }

    [Fact]
    public async Task CreateProduct_WithInvalidInput_ReturnsBadRequest()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "", name = "Steel bolt" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal(400, root.GetProperty("status").GetInt32());
        Assert.True(root.TryGetProperty("errors", out var errors));
        Assert.Equal(JsonValueKind.Object, errors.ValueKind);
    }

    [Fact]
    public async Task GetProduct_WhenMissing_ReturnsNotFound()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            $"/api/products/{Guid.NewGuid()}");

        await AssertProblemDetailsAsync(
            response,
            HttpStatusCode.NotFound,
            "Resource not found");
    }

    [Fact]
    public async Task SetProductActive_UpdatesState()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "sku-200", name = "Steel plate" });

        var created = await createResponse.Content
            .ReadFromJsonAsync<ProductResponse>();

        Assert.NotNull(created);

        var deactivateResponse = await client.PatchAsJsonAsync(
            $"/api/products/{created.Id}/active",
            new { isActive = false });

        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        var updated = await deactivateResponse.Content
            .ReadFromJsonAsync<ProductResponse>();

        Assert.NotNull(updated);
        Assert.False(updated.IsActive);
    }

    [Fact]
    public async Task CreateWarehouse_ReturnsCreated_AndCanBeListed()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync(
            "/api/warehouses",
            new { code = "wh-01", name = "Main warehouse" });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content
            .ReadFromJsonAsync<WarehouseResponse>();

        Assert.NotNull(created);
        Assert.Equal("WH-01", created.Code);

        var listResponse = await client.GetAsync("/api/warehouses");

        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        using var document = await JsonDocument.ParseAsync(
            await listResponse.Content.ReadAsStreamAsync());

        var root = document.RootElement;

        var items = root.GetProperty("items");

        Assert.Contains(
            items.EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == created.Id);

        var warehouses = root
            .GetProperty("items")
            .Deserialize<List<WarehouseResponse>>(
                new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(warehouses);
        Assert.Contains(warehouses, w => w.Id == created.Id);

        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(20, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, root.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task CreateWarehouse_WithDuplicateCode_ReturnsConflict()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync(
            "/api/warehouses",
            new { code = "wh-01", name = "Main" });

        var second = await client.PostAsJsonAsync(
            "/api/warehouses",
            new { code = "WH-01", name = "Secondary" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        await AssertProblemDetailsAsync(
            second,
            HttpStatusCode.Conflict,
            "Conflict");
    }

    [Fact]
    public async Task OpenApiDocument_ListsProductAndWarehouseOperations()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "application/json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.True(root.TryGetProperty("paths", out var paths));

        var pathEntries = paths.EnumerateObject().ToArray();

        Assert.Contains(
            pathEntries,
            path => path.Name.StartsWith(
                "/api/products",
                StringComparison.Ordinal));

        Assert.Contains(
            pathEntries,
            path => path.Name.StartsWith(
                "/api/warehouses",
                StringComparison.Ordinal));

        var createProductPath = Assert.Single(
            pathEntries,
            path =>
                path.Name.StartsWith(
                    "/api/products",
                    StringComparison.Ordinal)
                && path.Value.TryGetProperty("post", out _));

        var createProductOperation =
            createProductPath.Value.GetProperty("post");

        Assert.Equal(
            "CreateProduct",
            createProductOperation.GetProperty("operationId").GetString());

        Assert.Equal(
            "Create a product",
            createProductOperation.GetProperty("summary").GetString());
    }

    private static async Task AssertProblemDetailsAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatusCode,
        string expectedTitle)
    {
        Assert.Equal(expectedStatusCode, response.StatusCode);

        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;

        Assert.Equal(
            (int)expectedStatusCode,
            root.GetProperty("status").GetInt32());

        Assert.Equal(
            expectedTitle,
            root.GetProperty("title").GetString());

        Assert.False(string.IsNullOrWhiteSpace(
            root.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task ListProducts_AppliesSearchAndPagination()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "BOLT-100", name = "Steel bolt" });

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "PLATE-100", name = "Steel plate" });

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "WIRE-100", name = "Copper wire" });

        var response = await client.GetAsync(
            "/api/products?search=steel&page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;
        var items = root.GetProperty("items").EnumerateArray().ToArray();

        Assert.Single(items);
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(1, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, root.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, root.GetProperty("totalPages").GetInt32());
        Assert.Contains(
            "Steel",
            items[0].GetProperty("name").GetString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ListProducts_WhenPageSizeExceedsMaximum_ReturnsBadRequest()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(
            "/api/products?page=1&pageSize=101");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.True(
            document.RootElement.TryGetProperty("errors", out var errors));

        Assert.True(errors.TryGetProperty("pageSize", out _));
    }
}

public sealed class ForgeStockApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        "Host=localhost;Database=forgestock_test;Username=test;Password=test"
                });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IProductStore>();
            services.RemoveAll<IWarehouseStore>();

            services.AddSingleton<IProductStore>(new TestProductStore());
            services.AddSingleton<IWarehouseStore>(new TestWarehouseStore());
        });
    }

    private sealed class TestProductStore : IProductStore
    {
        private readonly List<Product> _products = [];

        public Task<bool> ExistsBySkuAsync(
            string sku,
            CancellationToken cancellationToken) =>
            Task.FromResult(_products.Any(p => p.Sku == sku));

        public Task<Product?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(_products.FirstOrDefault(p => p.Id == id));

        public Task<PagedResult<Product>> ListAsync(
            string? search,
            bool? isActive,
            int page,
            int pageSize,
            CancellationToken cancellationToken)
        {
            IEnumerable<Product> query = _products;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();

                query = query.Where(product =>
                    product.Sku.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || product.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            if (isActive.HasValue)
            {
                query = query.Where(product =>
                    product.IsActive == isActive.Value);
            }

            var ordered = query
                .OrderBy(product => product.Sku)
                .ThenBy(product => product.Id)
                .ToArray();

            var result = new PagedResult<Product>(
                ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
                page,
                pageSize,
                ordered.Length);

            return Task.FromResult(result);
        }

        public Task AddAsync(
            Product product,
            CancellationToken cancellationToken)
        {
            _products.Add(product);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class TestWarehouseStore : IWarehouseStore
    {
        private readonly List<Warehouse> _warehouses = [];

        public Task<bool> ExistsByCodeAsync(
            string code,
            CancellationToken cancellationToken) =>
            Task.FromResult(_warehouses.Any(w => w.Code == code));

        public Task<Warehouse?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(_warehouses.FirstOrDefault(w => w.Id == id));

        public Task<PagedResult<Warehouse>> ListAsync(
            string? search,
            bool? isActive,
            int page,
            int pageSize,
            CancellationToken cancellationToken)
        {
            IEnumerable<Warehouse> query = _warehouses;

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();

                query = query.Where(warehouse =>
                    warehouse.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || warehouse.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            if (isActive.HasValue)
            {
                query = query.Where(warehouse =>
                    warehouse.IsActive == isActive.Value);
            }

            var ordered = query
                .OrderBy(warehouse => warehouse.Code)
                .ThenBy(warehouse => warehouse.Id)
                .ToArray();

            var result = new PagedResult<Warehouse>(
                ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
                page,
                pageSize,
                ordered.Length);

            return Task.FromResult(result);
        }

        public Task AddAsync(
            Warehouse warehouse,
            CancellationToken cancellationToken)
        {
            _warehouses.Add(warehouse);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}