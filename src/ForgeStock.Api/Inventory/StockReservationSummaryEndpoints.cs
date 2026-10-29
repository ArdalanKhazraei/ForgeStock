using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class StockReservationSummaryEndpoints
{
    public static IEndpointRouteBuilder MapStockReservationSummaryEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/reports")
            .WithTags("Inventory Reports")
            .RequireAuthorization();

        group.MapGet("/reservations/summary", async (
            StockReservationSummaryQueryService service,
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
                && fromUtc.Value > toUtc.Value)
            {
                errors["fromUtc"] =
                [
                    "The start date must be earlier than or equal to the end date."
                ];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var filter = new StockReservationSummaryFilter(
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
                        ["summary"] =
                        [
                            result.Error
                                ?? "Invalid reservation summary parameters."
                        ]
                    });
            }

            var summary = result.Value!;

            return Results.Ok(new
            {
                summary.FromUtc,
                summary.ToUtc,
                summary.TotalReservationCount,
                summary.TotalQuantity,
                byStatus = summary.ByStatus
            });
        })
        .WithName("GetStockReservationSummary")
        .WithSummary("Summarize stock reservations")
        .WithDescription(
            "Returns reservation counts and quantities grouped by status " +
            "for an inclusive UTC creation-time window. Both fromUtc and " +
            "toUtc are required. Optional filters: productId and warehouseId.")
        .Produces<StockReservationSummaryOutput>(
            StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}
