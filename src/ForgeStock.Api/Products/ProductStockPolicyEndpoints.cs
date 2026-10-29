using ForgeStock.Application.Common;
using ForgeStock.Application.Products;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ForgeStock.Api.Products;

public static class ProductStockPolicyEndpoints
{
    public static IEndpointRouteBuilder MapProductStockPolicyEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut(
            "/api/products/{id:guid}/stock-policy",
            async (
                Guid id,
                UpdateProductStockPolicyRequest request,
                ProductService service,
                CancellationToken cancellationToken) =>
            {
                var result = await service.UpdateStockPolicyAsync(
                    id,
                    new UpdateProductStockPolicyInput(
                        request.ReorderLevel,
                        request.StandardUnitCost),
                    cancellationToken);

                return result.Status switch
                {
                    UseCaseStatus.Success =>
                        Results.Ok(ProductResponse.From(result.Value!)),

                    UseCaseStatus.NotFound =>
                        Results.Problem(
                            statusCode: StatusCodes.Status404NotFound,
                            title: "Resource not found",
                            detail: result.Error),

                    UseCaseStatus.Invalid =>
                        Results.ValidationProblem(
                            new Dictionary<string, string[]>
                            {
                                ["stockPolicy"] =
                                [
                                    result.Error ?? "Invalid stock policy."
                                ]
                            }),

                    UseCaseStatus.Conflict =>
                        Results.Problem(
                            statusCode: StatusCodes.Status409Conflict,
                            title: "Conflict",
                            detail: result.Error),

                    _ => Results.Problem(
                        statusCode: StatusCodes.Status500InternalServerError)
                };
            })
            .WithTags("Products")
            .WithName("UpdateProductStockPolicy")
            .WithSummary("Update product reorder level and standard unit cost")
            .Produces<ProductResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict)
            .RequireAuthorization();

        return endpoints;
    }
}
