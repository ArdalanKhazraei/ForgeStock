using ForgeStock.Application.Inventory;
using ForgeStock.Domain.Entities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Inventory;

public static class StockReservationEndpoints
{
    public static IEndpointRouteBuilder MapStockReservationEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/api/inventory/reservations")
            .WithTags("Inventory History")
            .RequireAuthorization();

        group.MapGet("/", async (
            StockReservationHistoryQueryService service,
            CancellationToken cancellationToken,
            Guid? productId = null,
            Guid? warehouseId = null,
            string? reference = null,
            string? status = null,
            DateTimeOffset? createdFromUtc = null,
            DateTimeOffset? createdToUtc = null,
            DateTimeOffset? completedFromUtc = null,
            DateTimeOffset? completedToUtc = null,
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

            StockReservationStatus? parsedStatus = null;

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<StockReservationStatus>(
                        status,
                        ignoreCase: true,
                        out var value)
                    || !Enum.IsDefined(value))
                {
                    errors["status"] =
                    [
                        "Status must be Active, Fulfilled, or Cancelled."
                    ];
                }
                else
                {
                    parsedStatus = value;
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

            AddDateRangeError(
                errors,
                "createdFromUtc",
                createdFromUtc,
                createdToUtc);

            AddDateRangeError(
                errors,
                "completedFromUtc",
                completedFromUtc,
                completedToUtc);

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var filter = new StockReservationHistoryFilter(
                ProductId: productId,
                WarehouseId: warehouseId,
                Reference: reference,
                Status: parsedStatus,
                CreatedFromUtc: createdFromUtc,
                CreatedToUtc: createdToUtc,
                CompletedFromUtc: completedFromUtc,
                CompletedToUtc: completedToUtc,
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
        .WithName("ListStockReservationHistory")
        .WithSummary("List stock reservation history")
        .WithDescription(
            "Returns a newest-first, paginated reservation history. " +
            "Filters can be combined. Date bounds are inclusive. " +
            "Completion-date filters exclude reservations that have not completed.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }

    private static void AddDateRangeError(
        IDictionary<string, string[]> errors,
        string key,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc)
    {
        if (fromUtc.HasValue
            && toUtc.HasValue
            && fromUtc.Value > toUtc.Value)
        {
            errors[key] =
            [
                "The start date must be earlier than or equal to the end date."
            ];
        }
    }
}
