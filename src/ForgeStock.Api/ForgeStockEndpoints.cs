using ForgeStock.Api.Products;
using ForgeStock.Api.Warehouses;
using ForgeStock.Application.Common;
using ForgeStock.Application.Products;
using ForgeStock.Application.Warehouses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Builder;

namespace ForgeStock.Api;

public static class ForgeStockEndpoints
{
    public static IEndpointRouteBuilder MapForgeStockEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapProductEndpoints();
        endpoints.MapWarehouseEndpoints();

        return endpoints;
    }

    private static IEndpointRouteBuilder MapProductEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/products")
            .WithTags("Products");

        group.MapPost("/", async (
            CreateProductRequest request,
            ProductService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateAsync(
                new CreateProductInput(request.Sku, request.Name),
                cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success => Results.Created(
                    $"/api/products/{result.Value!.Id}",
                    ProductResponse.From(result.Value)),
                UseCaseStatus.Invalid => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["product"] = [result.Error ?? "Invalid product."]
                    }),
                UseCaseStatus.Conflict => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Conflict",
                    detail: result.Error),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("CreateProduct")
        .WithSummary("Create a product")
        .WithDescription("Creates a product using a unique SKU.")
        .Produces<ProductResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/", async (
            ProductService service,
            CancellationToken cancellationToken,
            string? search = null,
            bool? isActive = null,
            int page = 1,
            int pageSize = 20) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (page < 1)
            {
                errors["page"] = ["Page must be at least 1."];
            }

            if (pageSize is < 1 or > 100)
            {
                errors["pageSize"] = ["Page size must be between 1 and 100."];
            }

            if (page >= 1
                && pageSize is >= 1 and <= 100
                && page > int.MaxValue / pageSize)
            {
                errors["page"] = ["The requested page is too large."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await service.ListAsync(
                search,
                isActive,
                page,
                pageSize,
                cancellationToken);

            return Results.Ok(new
            {
                items = result.Items.Select(ProductResponse.From),
                result.Page,
                result.PageSize,
                result.TotalCount,
                result.TotalPages
            });
        })
        .WithName("ListProducts")
        .WithSummary("List products")
        .WithDescription(
            "Returns a filtered page of products. Search matches SKU or name.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/{id:guid}", async (
            Guid id,
            ProductService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetByIdAsync(id, cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success =>
                    Results.Ok(ProductResponse.From(result.Value!)),
                UseCaseStatus.NotFound =>
                    Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Resource not found",
                        detail: result.Error),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("GetProduct")
        .WithSummary("Get a product")
        .WithDescription("Returns a product by its identifier.")
        .Produces<ProductResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPut("/{id:guid}", async (
            Guid id,
            RenameProductRequest request,
            ProductService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.RenameAsync(
                id,
                new RenameProductInput(request.Name),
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
                UseCaseStatus.Invalid => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["name"] = [result.Error ?? "Invalid name."]
                    }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("RenameProduct")
        .WithSummary("Rename a product")
        .WithDescription("Changes the name of an existing product.")
        .Produces<ProductResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPatch("/{id:guid}/active", async (
            Guid id,
            SetProductActiveRequest request,
            ProductService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.SetActiveAsync(
                id, request.IsActive, cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success =>
                    Results.Ok(ProductResponse.From(result.Value!)),
                UseCaseStatus.NotFound =>
                    Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Resource not found",
                        detail: result.Error),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("SetProductActive")
        .WithSummary("Set product active status")
        .WithDescription("Activates or deactivates an existing product.")
        .Produces<ProductResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }

    private static IEndpointRouteBuilder MapWarehouseEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/warehouses")
            .WithTags("Warehouses");

        group.MapPost("/", async (
            CreateWarehouseRequest request,
            WarehouseService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateAsync(
                new CreateWarehouseInput(request.Code, request.Name),
                cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success => Results.Created(
                    $"/api/warehouses/{result.Value!.Id}",
                    WarehouseResponse.From(result.Value)),
                UseCaseStatus.Invalid => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["warehouse"] = [result.Error ?? "Invalid warehouse."]
                    }),
                UseCaseStatus.Conflict => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Conflict",
                    detail: result.Error),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("CreateWarehouse")
        .WithSummary("Create a warehouse")
        .WithDescription("Creates a warehouse using a unique warehouse code.")
        .Produces<WarehouseResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/", async (
            WarehouseService service,
            CancellationToken cancellationToken,
            string? search = null,
            bool? isActive = null,
            int page = 1,
            int pageSize = 20) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (page < 1)
            {
                errors["page"] = ["Page must be at least 1."];
            }

            if (pageSize is < 1 or > 100)
            {
                errors["pageSize"] = ["Page size must be between 1 and 100."];
            }

            if (page >= 1
                && pageSize is >= 1 and <= 100
                && page > int.MaxValue / pageSize)
            {
                errors["page"] = ["The requested page is too large."];
            }

            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await service.ListAsync(
                search,
                isActive,
                page,
                pageSize,
                cancellationToken);

            return Results.Ok(new
            {
                items = result.Items.Select(WarehouseResponse.From),
                result.Page,
                result.PageSize,
                result.TotalCount,
                result.TotalPages
            });
        })
        .WithName("ListWarehouses")
        .WithSummary("List warehouses")
        .WithDescription(
            "Returns a filtered page of warehouses. Search matches code or name.")
        .Produces(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapGet("/{id:guid}", async (
            Guid id,
            WarehouseService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.GetByIdAsync(id, cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success =>
                    Results.Ok(WarehouseResponse.From(result.Value!)),
                UseCaseStatus.NotFound =>
                    Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Resource not found",
                        detail: result.Error),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("GetWarehouse")
        .WithSummary("Get a warehouse")
        .WithDescription("Returns a warehouse by its identifier.")
        .Produces<WarehouseResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPut("/{id:guid}", async (
            Guid id,
            RenameWarehouseRequest request,
            WarehouseService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.RenameAsync(
                id,
                new RenameWarehouseInput(request.Name),
                cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success =>
                    Results.Ok(WarehouseResponse.From(result.Value!)),
                UseCaseStatus.NotFound =>
                    Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Resource not found",
                        detail: result.Error),
                UseCaseStatus.Invalid => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["name"] = [result.Error ?? "Invalid name."]
                    }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("RenameWarehouse")
        .WithSummary("Rename a warehouse")
        .WithDescription("Changes the name of an existing warehouse.")
        .Produces<WarehouseResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        group.MapPatch("/{id:guid}/active", async (
            Guid id,
            SetWarehouseActiveRequest request,
            WarehouseService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.SetActiveAsync(
                id, request.IsActive, cancellationToken);

            return result.Status switch
            {
                UseCaseStatus.Success =>
                    Results.Ok(WarehouseResponse.From(result.Value!)),
                UseCaseStatus.NotFound =>
                    Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Resource not found",
                        detail: result.Error),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("SetWarehouseActive")
        .WithSummary("Set warehouse active status")
        .WithDescription("Activates or deactivates an existing warehouse.")
        .Produces<WarehouseResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status500InternalServerError);

        return endpoints;
    }
}