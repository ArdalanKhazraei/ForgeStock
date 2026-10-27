
using ForgeStock.Application.Products;
using ForgeStock.Application.Warehouses;
using ForgeStock.Infrastructure.Persistence;
using ForgeStock.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ForgeStock.Application.Inventory;
using ForgeStock.Infrastructure.Operations;

namespace ForgeStock.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' was not configured.");

        services.AddDbContext<ForgeStockDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IProductStore, EfProductStore>();
        services.AddScoped<IWarehouseStore, EfWarehouseStore>();

        services.AddScoped<ProductService>();
        services.AddScoped<WarehouseService>();

        services.AddScoped<
            IInventoryOperationStore,
            EfInventoryOperationStore>();

        services.AddScoped<InventoryOperationService>();
        services.AddScoped<StockReservationService>();
        services.AddScoped<StockTransferService>();

        services.AddScoped<
            IInventoryBalanceReadStore,
            EfInventoryBalanceReadStore>();

        services.AddScoped<InventoryBalanceQueryService>();

        services.AddScoped<
            IStockMovementHistoryReadStore,
            EfStockMovementHistoryReadStore>();

        services.AddScoped<StockMovementHistoryQueryService>();

        services.AddScoped<
            IStockReservationHistoryReadStore,
            EfStockReservationHistoryReadStore>();

        services.AddScoped<StockReservationHistoryQueryService>();

        services.AddScoped<
            IInventoryBalanceReportReadStore,
            EfInventoryBalanceReportReadStore>();

        services.AddScoped<InventoryBalanceReportQueryService>();

        services.AddScoped<
            IStockMovementSummaryReadStore,
            EfStockMovementSummaryReadStore>();

        services.AddScoped<StockMovementSummaryQueryService>();

        services.AddScoped<
            IStockMovementTrendsReadStore,
            EfStockMovementTrendsReadStore>();

        services.AddScoped<StockMovementTrendsQueryService>();

        services.AddScoped<
            IStockReservationSummaryReadStore,
            EfStockReservationSummaryReadStore>();

        services.AddScoped<StockReservationSummaryQueryService>();

        services.AddScoped<
            IStockTransferSummaryReadStore,
            EfStockTransferSummaryReadStore>();

        services.AddScoped<StockTransferSummaryQueryService>();

        services.AddScoped<
            IInventoryStockHealthReadStore,
            EfInventoryStockHealthReadStore>();

        services.AddScoped<LowStockReportQueryService>();
        services.AddScoped<InventoryValuationReportQueryService>();

        services.AddScoped<InventoryReconciliationChecker>();

        services.AddSingleton<InventoryReconciliationStatus>();

        return services;
    }
}
