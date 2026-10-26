
using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class StockMovementTrendsEndpoints
{
    public static IEndpointRouteBuilder MapStockMovementTrendsEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/reports")
            .WithTags("Inventory Reports")
            .RequireAuthorization();

        group.MapGet("/movements/trends", async (
            StockMovementTrendsQueryService service,
            CancellationToken cancellationToken,
            DateTimeOffset? fromUtc = null,
            DateTimeOffset? toUtc = null,
            Guid? productId = null,
            Guid? warehouseId = null) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (!fromUtc.HasValue)
            {
                errors["fromUtc"] =
                [
                    "The fromUtc parameter is required."
                ];
            }

            if (!toUtc.HasValue)
            {
                errors["toUtc"] =
                [
                    "The toUtc parameter is required."
                ];
            }

            if (productId == Guid.Empty)
            {
                errors["productId"] =
                [
                    "Product ID cannot be empty."
                ];
            }

            if (warehouseId == Guid.Empty)
            {
                errors["warehouseId"] =
                [
                    "Warehouse ID cannot be empty."
                ];
            }

            if (fromUtc.HasValue
                && toUtc.HasValue
                && fromUtc.Value >= toUtc.Value)
            {
                errors["fromUtc"] =
                [
                    "The start date must be earlier than the end date."
                ];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var filter = new StockMovementTrendsFilter(
                FromUtc: fromUtc!.Value,
                ToUtc: toUtc!.Value,
                ProductId: productId,
                WarehouseId: warehouseId);

            var result = await service.GetAsync(
                filter,
                cancellationToken);

            if (result.Status == UseCaseStatus.Invalid)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["trends"] =
                        [
                            result.Error ?? "Invalid trend parameters."
                        ]
                    });
            }

            return Results.Ok(result.Value);
        })
        .WithName("GetStockMovementTrends")
        .WithSummary("Get daily receipt and shipment trends")
        .WithDescription(
            "Returns daily UTC receipt and shipment counts and quantities " +
            "for a half-open time window: fromUtc inclusive and toUtc " +
            "exclusive. Every UTC day in the range is returned, including " +
            "days without matching movements. Optional filters: productId " +
            "and warehouseId.")
        .Produces<StockMovementTrendsOutput>(
            StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}
