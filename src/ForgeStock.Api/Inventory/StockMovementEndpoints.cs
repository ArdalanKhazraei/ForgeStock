using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class StockMovementEndpoints
{
    public static IEndpointRouteBuilder MapStockMovementEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/movements")
            .WithTags("Inventory History")
            .RequireAuthorization();

        group.MapGet("/", async (
            StockMovementHistoryQueryService service,
            CancellationToken cancellationToken,
            Guid? productId = null,
            Guid? warehouseId = null,
            string? type = null,
            string? reference = null,
            Guid? operationId = null,
            DateTimeOffset? occurredFromUtc = null,
            DateTimeOffset? occurredToUtc = null,
            int page = 1,
            int pageSize = 20) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (productId == Guid.Empty)
            {
                errors["productId"] = ["Product ID cannot be empty."];
            }

            if (warehouseId == Guid.Empty)
            {
                errors["warehouseId"] = ["Warehouse ID cannot be empty."];
            }

            if (operationId == Guid.Empty)
            {
                errors["operationId"] = ["Operation ID cannot be empty."];
            }

            StockMovementType? parsedType = null;

            if (!string.IsNullOrWhiteSpace(type))
            {
                if (!Enum.TryParse<StockMovementType>(
                        type,
                        ignoreCase: true,
                        out var value)
                    || !Enum.IsDefined(value))
                {
                    errors["type"] =
                    [
                        "Type must be Receipt, Shipment, Adjustment, TransferIn, or TransferOut."
                    ];
                }
                else
                {
                    parsedType = value;
                }
            }

            if (page < 1)
            {
                errors["page"] = ["Page must be at least 1."];
            }

            if (pageSize is < 1 or > 100)
            {
                errors["pageSize"] =
                [
                    "Page size must be between 1 and 100."
                ];
            }

            if (page >= 1
                && pageSize is >= 1 and <= 100
                && page > int.MaxValue / pageSize)
            {
                errors["page"] = ["The requested page is too large."];
            }

            if (occurredFromUtc.HasValue
                && occurredToUtc.HasValue
                && occurredFromUtc.Value > occurredToUtc.Value)
            {
                errors["occurredFromUtc"] =
                [
                    "The start date must be earlier than or equal to the end date."
                ];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var filter = new StockMovementHistoryFilter(
                ProductId: productId,
                WarehouseId: warehouseId,
                Type: parsedType,
                Reference: reference,
                OperationId: operationId,
                OccurredFromUtc: occurredFromUtc,
                OccurredToUtc: occurredToUtc,
                Page: page,
                PageSize: pageSize);

            var result = await service.ListAsync(
                filter,
                cancellationToken);

            return Results.Ok(new
            {
                items = result.Items,
                result.Page,
                result.PageSize,
                result.TotalCount,
                result.TotalPages
            });
        })
        .WithName("ListStockMovementHistory")
        .WithSummary("List stock movement history")
        .WithDescription(
            "Returns a newest-first, paginated history of stock movements. " +
            "Filters may be combined. Date bounds are inclusive. " +
            "Valid movement types: Receipt, Shipment, Adjustment, TransferIn, TransferOut.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}
