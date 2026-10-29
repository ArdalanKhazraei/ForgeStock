using ForgeStock.Application.Common;
using ForgeStock.Application.Inventory;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class StockTransferSummaryEndpoints
{
    public static IEndpointRouteBuilder MapStockTransferSummaryEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/reports")
            .WithTags("Inventory Reports")
            .RequireAuthorization();

        group.MapGet("/transfers/summary", async (
            StockTransferSummaryQueryService service,
            CancellationToken cancellationToken,
            DateTimeOffset? fromUtc = null,
            DateTimeOffset? toUtc = null,
            Guid? productId = null,
            Guid? sourceWarehouseId = null,
            Guid? destinationWarehouseId = null) =>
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

            if (sourceWarehouseId == Guid.Empty)
            {
                errors["sourceWarehouseId"] =
                [
                    "Source warehouse ID cannot be empty."
                ];
            }

            if (destinationWarehouseId == Guid.Empty)
            {
                errors["destinationWarehouseId"] =
                [
                    "Destination warehouse ID cannot be empty."
                ];
            }

            if (sourceWarehouseId.HasValue
                && destinationWarehouseId.HasValue
                && sourceWarehouseId == destinationWarehouseId)
            {
                errors["destinationWarehouseId"] =
                [
                    "Source and destination warehouses must be different."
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

            var filter = new StockTransferSummaryFilter(
                FromUtc: fromUtc!.Value,
                ToUtc: toUtc!.Value,
                ProductId: productId,
                SourceWarehouseId: sourceWarehouseId,
                DestinationWarehouseId: destinationWarehouseId);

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
                                ?? "Invalid transfer summary parameters."
                        ]
                    });
            }

            var summary = result.Value!;

            return Results.Ok(new
            {
                summary.FromUtc,
                summary.ToUtc,
                summary.TotalTransferCount,
                summary.TotalQuantity,
                byRoute = summary.ByRoute
            });
        })
        .WithName("GetStockTransferSummary")
        .WithSummary("Summarize stock transfers")
        .WithDescription(
            "Returns transfer counts and quantities grouped by source " +
            "and destination warehouse. Each transfer is counted once " +
            "using its TransferOut movement. Both fromUtc and toUtc are " +
            "required and inclusive. Optional filters: productId, " +
            "sourceWarehouseId and destinationWarehouseId.")
        .Produces<StockTransferSummaryOutput>(
            StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}
