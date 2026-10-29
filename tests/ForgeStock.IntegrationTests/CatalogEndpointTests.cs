using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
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

    [Theory]
    [InlineData("asc", "Alpha")]
    [InlineData("desc", "Gamma")]
    public async Task ListProducts_SortsByName(
        string direction,
        string expectedFirstName)
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-B", name = "Beta" });

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-C", name = "Gamma" });

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-A", name = "Alpha" });

        var response = await client.GetAsync(
            $"/api/products?sortBy=name&sortDirection={direction}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var items = document.RootElement
            .GetProperty("items")
            .EnumerateArray()
            .ToArray();

        Assert.Equal(3, items.Length);
        Assert.Equal(
            expectedFirstName,
            items[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task ListWarehouses_SortsByCodeAscending()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/warehouses",
            new { code = "WH-C", name = "Third" });

        await client.PostAsJsonAsync(
            "/api/warehouses",
            new { code = "WH-A", name = "First" });

        await client.PostAsJsonAsync(
            "/api/warehouses",
            new { code = "WH-B", name = "Second" });

        var response = await client.GetAsync(
            "/api/warehouses?sortBy=code&sortDirection=asc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var items = document.RootElement
            .GetProperty("items")
            .EnumerateArray()
            .ToArray();

        Assert.Equal(3, items.Length);
        Assert.Equal("WH-A", items[0].GetProperty("code").GetString());
        Assert.Equal("WH-B", items[1].GetProperty("code").GetString());
        Assert.Equal("WH-C", items[2].GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("/api/products?sortBy=price", "sortBy")]
    [InlineData("/api/warehouses?sortBy=price", "sortBy")]
    [InlineData("/api/products?sortDirection=random", "sortDirection")]
    [InlineData("/api/warehouses?sortDirection=random", "sortDirection")]
    public async Task ListCatalog_WithInvalidSorting_ReturnsValidationProblem(
        string requestUri,
        string expectedErrorKey)
    {
        using var factory = new ForgeStockApiFactory();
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
        Assert.True(root.GetProperty("errors")
            .TryGetProperty(expectedErrorKey, out _));
    }

    [Fact]
    public async Task ListProducts_SortsBeforeApplyingPagination()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-C", name = "Charlie" });

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-A", name = "Alpha" });

        await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "SKU-B", name = "Bravo" });

        var response = await client.GetAsync(
            "/api/products?sortBy=name&sortDirection=asc&page=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;
        var items = root.GetProperty("items").EnumerateArray().ToArray();

        Assert.Single(items);
        Assert.Equal("Bravo", items[0].GetProperty("name").GetString());
        Assert.Equal(2, root.GetProperty("page").GetInt32());
        Assert.Equal(3, root.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task RenameProduct_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.PutAsJsonAsync(
            $"/api/products/{Guid.NewGuid()}",
            new { name = "Renamed product" });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task SetProductActive_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.PatchAsJsonAsync(
            $"/api/products/{Guid.NewGuid()}/active",
            new { isActive = false });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateWarehouse_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/warehouses",
            new
            {
                code = "AUTH-WH-100",
                name = "Authorization test warehouse"
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task RenameWarehouse_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.PutAsJsonAsync(
            $"/api/warehouses/{Guid.NewGuid()}",
            new { name = "Renamed warehouse" });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task SetWarehouseActive_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.PatchAsJsonAsync(
            $"/api/warehouses/{Guid.NewGuid()}/active",
            new { isActive = false });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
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

    [Fact]
    public async Task CreateProduct_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var factory = new ForgeStockApiFactory();

        // Bypass the factory's normal authenticated-client configuration.
        using var client = factory.Server.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "AUTH-100", name = "Authentication test" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_WithAuthentication_ReturnsCreated()
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/products",
            new { sku = "AUTH-200", name = "Authorized product" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/inventory/movements")]
    [InlineData("/api/inventory/reservations")]
    public async Task InventoryHistory_WithoutAuthentication_ReturnsUnauthorized(
        string path)
    {
        using var factory = new ForgeStockApiFactory();
        using var client = factory.Server.CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
                        "Host=localhost;Database=forgestock_test;Username=test;Password=test",
                    ["Authentication:Jwt:Issuer"] = "ForgeStock.Tests",
                    ["Authentication:Jwt:Audience"] = "ForgeStock.Api.Tests",
                    ["Authentication:Jwt:SigningKey"] =
                        "integration-test-signing-key-at-least-32-bytes-long",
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
            string sortBy,
            string sortDirection,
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

            IOrderedEnumerable<Product> ordered = (sortBy, sortDirection) switch
            {
                ("sku", "asc") => query.OrderBy(product => product.Sku),
                ("sku", "desc") => query.OrderByDescending(product => product.Sku),
                ("name", "asc") => query.OrderBy(product => product.Name),
                ("name", "desc") => query.OrderByDescending(product => product.Name),
                _ => query.OrderBy(product => product.Sku)
            };

            var items = ordered
                .ThenBy(product => product.Id)
                .ToArray();

            return Task.FromResult(new PagedResult<Product>(
                items.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
                page,
                pageSize,
                items.Length));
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
            string sortBy,
            string sortDirection,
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

            IOrderedEnumerable<Warehouse> ordered = (sortBy, sortDirection) switch
            {
                ("code", "asc") => query.OrderBy(warehouse => warehouse.Code),
                ("code", "desc") => query.OrderByDescending(warehouse => warehouse.Code),
                ("name", "asc") => query.OrderBy(warehouse => warehouse.Name),
                ("name", "desc") => query.OrderByDescending(warehouse => warehouse.Name),
                _ => query.OrderBy(warehouse => warehouse.Code)
            };

            var items = ordered
                .ThenBy(warehouse => warehouse.Id)
                .ToArray();

            return Task.FromResult(new PagedResult<Warehouse>(
                items.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
                page,
                pageSize,
                items.Length));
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
