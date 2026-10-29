using ForgeStock.Domain.Entities;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;

namespace ForgeStock.IntegrationTests;

public sealed class CatalogSortingPersistenceTests : IAsyncLifetime
{
    private readonly PostgresTestDatabase _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ProductStore_SortsByNameBeforePagination()
    {
        var products = new[]
        {
            new Product("SORT-C", "Charlie"),
            new Product("SORT-A", "Alpha"),
            new Product("SORT-B", "Bravo")
        };

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Products.AddRange(products);
            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();
        var store = new EfProductStore(queryDb);

        var ascending = await store.ListAsync(
            search: null,
            isActive: null,
            page: 1,
            pageSize: 3,
            sortBy: "name",
            sortDirection: "asc",
            cancellationToken: CancellationToken.None);

        Assert.Equal(
            ["Alpha", "Bravo", "Charlie"],
            ascending.Items.Select(product => product.Name).ToArray());

        var secondPage = await store.ListAsync(
            search: null,
            isActive: null,
            page: 2,
            pageSize: 1,
            sortBy: "name",
            sortDirection: "asc",
            cancellationToken: CancellationToken.None);

        Assert.Single(secondPage.Items);
        Assert.Equal("Bravo", secondPage.Items[0].Name);
        Assert.Equal(3, secondPage.TotalCount);

        var descending = await store.ListAsync(
            search: null,
            isActive: null,
            page: 1,
            pageSize: 3,
            sortBy: "name",
            sortDirection: "desc",
            cancellationToken: CancellationToken.None);

        Assert.Equal(
            ["Charlie", "Bravo", "Alpha"],
            descending.Items.Select(product => product.Name).ToArray());
    }

    [Fact]
    public async Task WarehouseStore_SortsByNameInBothDirections()
    {
        var warehouses = new[]
        {
            new Warehouse("SORT-C", "Charlie"),
            new Warehouse("SORT-A", "Alpha"),
            new Warehouse("SORT-B", "Bravo")
        };

        await using (var seedDb = _database.CreateDbContext())
        {
            seedDb.Warehouses.AddRange(warehouses);
            await seedDb.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateDbContext();
        var store = new EfWarehouseStore(queryDb);

        var ascending = await store.ListAsync(
            search: null,
            isActive: null,
            page: 1,
            pageSize: 3,
            sortBy: "name",
            sortDirection: "asc",
            cancellationToken: CancellationToken.None);

        Assert.Equal(
            ["Alpha", "Bravo", "Charlie"],
            ascending.Items.Select(warehouse => warehouse.Name).ToArray());

        var descending = await store.ListAsync(
            search: null,
            isActive: null,
            page: 1,
            pageSize: 3,
            sortBy: "name",
            sortDirection: "desc",
            cancellationToken: CancellationToken.None);

        Assert.Equal(
            ["Charlie", "Bravo", "Alpha"],
            descending.Items.Select(warehouse => warehouse.Name).ToArray());
    }
}
