
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class InventoryBalanceReportEndpoints
{
    public static IEndpointRouteBuilder MapInventoryBalanceReportEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/balances")
            .WithTags("Inventory Reports")
            .RequireAuthorization();

        group.MapGet("/", async (
            InventoryBalanceReportQueryService service,
            CancellationToken cancellationToken,
            Guid? productId = null,
            Guid? warehouseId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            var result = await service.ListAsync(
                new InventoryBalanceReportFilter(
                    productId,
                    warehouseId,
                    page,
                    pageSize),
                cancellationToken);

            if (result.Status == UseCaseStatus.Invalid)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["report"] = [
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
        .WithName("GetInventoryBalanceReport")
        .WithSummary("Report inventory balances")
        .WithDescription(
            "Returns on-hand, reserved, and available quantities by " +
            "product and warehouse. Optional filters: productId and " +
            "warehouseId. Results are paginated.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}
