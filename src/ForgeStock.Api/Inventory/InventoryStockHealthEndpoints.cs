using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class InventoryStockHealthEndpoints
{
    public static IEndpointRouteBuilder MapInventoryStockHealthEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/reports")
            .WithTags("Inventory Reports")
            .RequireAuthorization();

        group.MapGet("/low-stock", async (
            LowStockReportQueryService service,
            CancellationToken cancellationToken,
            Guid? productId = null,
            Guid? warehouseId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            var result = await service.ListAsync(
                new StockHealthReportFilter(
                    productId, warehouseId, page, pageSize),
                cancellationToken);

            if (result.Status == UseCaseStatus.Invalid)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["report"] =
                        [
                            result.Error ?? "Invalid report parameters."
                        ]
                    });
            }

            var pageResult = result.Value!;

            return Results.Ok(new
            {
                items = pageResult.Items,
                pageResult.Page,
                pageResult.PageSize,
                pageResult.TotalCount,
                pageResult.TotalPages
            });
        })
        .WithName("GetLowStockReport")
        .WithSummary("Report products at or below their reorder level")
        .WithDescription(
            "Reports persisted product/warehouse balances whose available " +
            "quantity is at or below a positive product reorder level. " +
            "Supports productId, warehouseId, page and pageSize filters.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/valuation", async (
            InventoryValuationReportQueryService service,
            CancellationToken cancellationToken,
            Guid? productId = null,
            Guid? warehouseId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            var result = await service.GetAsync(
                new StockHealthReportFilter(
                    productId, warehouseId, page, pageSize),
                cancellationToken);

            if (result.Status == UseCaseStatus.Invalid)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["report"] =
                        [
                            result.Error ?? "Invalid report parameters."
                        ]
                    });
            }

            var report = result.Value!;

            return Results.Ok(new
            {
                items = report.Page.Items,
                report.Page.Page,
                report.Page.PageSize,
                report.Page.TotalCount,
                report.Page.TotalPages,
                report.TotalInventoryValue
            });
        })
        .WithName("GetInventoryValuationReport")
        .WithSummary("Report inventory value at standard unit cost")
        .WithDescription(
            "Values on-hand quantity at each product's standard unit cost. " +
            "The total covers all matching inventory balances, not just " +
            "the returned page. Supports productId and warehouseId filters.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }
}
