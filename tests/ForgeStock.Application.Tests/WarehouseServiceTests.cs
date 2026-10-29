using ForgeStock.Application.Common;
using ForgeStock.Application.Warehouses;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Application.Tests;

public sealed class WarehouseServiceTests
{
    [Fact]
    public async Task CreateAsync_WithValidInput_CreatesWarehouse()
    {
        var store = new FakeWarehouseStore();
        var service = new WarehouseService(store);

        var result = await service.CreateAsync(
            new CreateWarehouseInput(" wh-1 ", " Main warehouse "));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.Equal("WH-1", result.Value.Code);
        Assert.Equal("Main warehouse", result.Value.Name);
        Assert.True(result.Value.IsActive);
        Assert.Single(store.Warehouses);
    }

    [Fact]
    public async Task CreateAsync_WithInvalidInput_ReturnsInvalid()
    {
        var service = new WarehouseService(new FakeWarehouseStore());

        var result = await service.CreateAsync(
            new CreateWarehouseInput("WH-1", " "));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task CreateAsync_WithExistingCode_ReturnsConflict()
    {
        var store = new FakeWarehouseStore();
        store.Warehouses.Add(new Warehouse("WH-1", "Existing"));
        var service = new WarehouseService(store);

        var result = await service.CreateAsync(
            new CreateWarehouseInput("wh-1", "Another"));

        Assert.Equal(UseCaseStatus.Conflict, result.Status);
        Assert.Single(store.Warehouses);
    }

    [Fact]
    public async Task CreateAsync_WhenDatabaseReportsUniqueConflict_ReturnsConflict()
    {
        var store = new FakeWarehouseStore
        {
            ConflictOnSave = true
        };
        var service = new WarehouseService(store);

        var result = await service.CreateAsync(
            new CreateWarehouseInput("WH-1", "Main"));

        Assert.Equal(UseCaseStatus.Conflict, result.Status);
        Assert.Contains("warehouse", result.Error);
    }

    [Fact]
    public async Task GetByIdAsync_WhenMissing_ReturnsNotFound()
    {
        var service = new WarehouseService(new FakeWarehouseStore());

        var result = await service.GetByIdAsync(Guid.NewGuid());

        Assert.Equal(UseCaseStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task ListAsync_ReturnsWarehouses()
    {
        var store = new FakeWarehouseStore();
        store.Warehouses.Add(new Warehouse("WH-B", "Second"));
        store.Warehouses.Add(new Warehouse("WH-A", "First"));
        var service = new WarehouseService(store);

        var result = await service.ListAsync(
            search: null,
            isActive: null,
            page: 1,
            pageSize: 20);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.Contains(result.Items, warehouse => warehouse.Code == "WH-A");
        Assert.Contains(result.Items, warehouse => warehouse.Code == "WH-B");
    }

    [Fact]
    public async Task RenameAsync_UpdatesName()
    {
        var store = new FakeWarehouseStore();
        var warehouse = new Warehouse("WH-1", "Old name");
        store.Warehouses.Add(warehouse);
        var service = new WarehouseService(store);

        var result = await service.RenameAsync(
            warehouse.Id,
            new RenameWarehouseInput("New name"));

        Assert.Equal(UseCaseStatus.Success, result.Status);
        Assert.Equal("New name", result.Value!.Name);
    }

    [Fact]
    public async Task RenameAsync_WithInvalidName_ReturnsInvalid()
    {
        var store = new FakeWarehouseStore();
        var warehouse = new Warehouse("WH-1", "Name");
        store.Warehouses.Add(warehouse);
        var service = new WarehouseService(store);

        var result = await service.RenameAsync(
            warehouse.Id,
            new RenameWarehouseInput(" "));

        Assert.Equal(UseCaseStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task SetActiveAsync_TogglesWarehouseState()
    {
        var store = new FakeWarehouseStore();
        var warehouse = new Warehouse("WH-1", "Main");
        store.Warehouses.Add(warehouse);
        var service = new WarehouseService(store);

        var deactivated = await service.SetActiveAsync(warehouse.Id, false);
        var reactivated = await service.SetActiveAsync(warehouse.Id, true);

        Assert.False(deactivated.Value!.IsActive);
        Assert.True(reactivated.Value!.IsActive);
    }

    private sealed class FakeWarehouseStore : IWarehouseStore
    {
        public List<Warehouse> Warehouses { get; } = [];
        public bool ConflictOnSave { get; init; }

        public Task<bool> ExistsByCodeAsync(
            string code,
            CancellationToken cancellationToken) =>
            Task.FromResult(Warehouses.Any(w => w.Code == code));

        public Task<Warehouse?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult(Warehouses.FirstOrDefault(w => w.Id == id));

        public Task<PagedResult<Warehouse>> ListAsync(
            string? search,
            bool? isActive,
            int page,
            int pageSize,
            string sortBy,
            string sortDirection,
            CancellationToken cancellationToken)
        {
            IEnumerable<Warehouse> query = Warehouses;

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
            Warehouses.Add(warehouse);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (ConflictOnSave)
            {
                throw new PersistenceConflictException(
                    "A warehouse with that code already exists.");
            }

            return Task.CompletedTask;
        }
    }
}
