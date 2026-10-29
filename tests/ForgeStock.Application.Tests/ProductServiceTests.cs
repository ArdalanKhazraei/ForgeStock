using ForgeStock.Application.Common;
using ForgeStock.Application.Products;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Tests;

public sealed class ProductServiceTests
{
    [Fact]
    public async Task CreateAsync_WithValidInput_CreatesProduct()
    {
        var store = new FakeProductStore();
        var service = new ProductService(store);

        var result = await service.CreateAsync(
            new CreateProductInput(" sku-1 ", " Widget "));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal("SKU-1", result.Value.Sku);
        Assert.Equal("Widget", result.Value.Name);
        Assert.True(result.Value.IsActive);
        Assert.Single(store.Products);
    }

    [Fact]
    public async Task CreateAsync_WithInvalidInput_ReturnsInvalid()
    {
        var service = new ProductService(new FakeProductStore());

        var result = await service.CreateAsync(
            new CreateProductInput("", "Widget"));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task CreateAsync_WithExistingSku_ReturnsConflict()
    {
        var store = new FakeProductStore();
        store.Products.Add(new Product("SKU-1", "Existing"));
        var service = new ProductService(store);

        var result = await service.CreateAsync(
            new CreateProductInput("sku-1", "Another"));

        Assert.Equal(UseCaseStatus.Conflict, result.Status);
        Assert.Single(store.Products);
    }

    [Fact]
    public async Task CreateAsync_WhenDatabaseReportsUniqueConflict_ReturnsConflict()
    {
        var store = new FakeProductStore
        {
            ConflictOnSave = true
        };
        var service = new ProductService(store);

        var result = await service.CreateAsync(
            new CreateProductInput("SKU-1", "Widget"));

        Assert.Equal(UseCaseStatus.Conflict, result.Status);
        Assert.Contains("SKU", result.Error);
    }

    [Fact]
    public async Task GetByIdAsync_WhenMissing_ReturnsNotFound()
    {
        var service = new ProductService(new FakeProductStore());

        var result = await service.GetByIdAsync(Guid.NewGuid());

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task ListAsync_ReturnsProducts()
    {
        var store = new FakeProductStore();
        store.Products.Add(new Product("SKU-B", "Second"));
        store.Products.Add(new Product("SKU-A", "First"));
        var service = new ProductService(store);

        var result = await service.ListAsync(
            search: null,
            isActive: null,
            page: 1,
            pageSize: 20);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.Equal(1, result.Page);
        Assert.Equal(20, result.PageSize);
        Assert.Contains(result.Items, product => product.Sku == "SKU-A");
        Assert.Contains(result.Items, product => product.Sku == "SKU-B");
    }

    [Fact]
    public async Task RenameAsync_UpdatesName()
    {
        var store = new FakeProductStore();
        var product = new Product("SKU-1", "Old name");
        store.Products.Add(product);
        var service = new ProductService(store);

        var result = await service.RenameAsync(
            product.Id,
            new RenameProductInput("New name"));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal("New name", result.Value!.Name);
    }

    [Fact]
    public async Task RenameAsync_WithInvalidName_ReturnsInvalid()
    {
        var store = new FakeProductStore();
        var product = new Product("SKU-1", "Name");
        store.Products.Add(product);
        var service = new ProductService(store);

        var result = await service.RenameAsync(
            product.Id,
            new RenameProductInput(" "));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task SetActiveAsync_TogglesProductState()
    {
        var store = new FakeProductStore();
        var product = new Product("SKU-1", "Widget");
        store.Products.Add(product);
        var service = new ProductService(store);

        var deactivated = await service.SetActiveAsync(product.Id, false);
        var reactivated = await service.SetActiveAsync(product.Id, true);

        Assert.False(deactivated.Value!.IsActive);
        Assert.True(reactivated.Value!.IsActive);
    }

    private sealed class FakeProductStore : IProductStore
    {
        public List<Product> Products { get; } = [];
        public bool ConflictOnSave { get; init; }

        public Task<bool> ExistsBySkuAsync(
            string sku,
            CancellationToken cancellationToken) =>
            Task.FromResult(Products.Any(p => p.Sku == sku));

        public Task<Product?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(Products.FirstOrDefault(p => p.Id == id));

        public Task<PagedResult<Product>> ListAsync(
            string? search,
            bool? isActive,
            int page,
            int pageSize,
            string sortBy,
            string sortDirection,
            CancellationToken cancellationToken)
        {
            IEnumerable<Product> query = Products;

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
            Products.Add(product);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (ConflictOnSave)
            {
                throw new PersistenceConflictException(
                    "A product with that SKU already exists.");
            }

            return Task.CompletedTask;
        }
    }
}
