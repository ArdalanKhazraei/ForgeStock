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
        var group = endpoints.MapGroup("/api/products");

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
                UseCaseStatus.Conflict => Results.Conflict(
                    new { error = result.Error }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("CreateProduct");

        group.MapGet("/", async (
            ProductService service,
            CancellationToken cancellationToken) =>
        {
            var products = await service.ListAsync(cancellationToken);

            return Results.Ok(products.Select(ProductResponse.From));
        })
        .WithName("ListProducts");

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
                    Results.NotFound(new { error = result.Error }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("GetProduct");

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
                    Results.NotFound(new { error = result.Error }),
                UseCaseStatus.Invalid => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["name"] = [result.Error ?? "Invalid name."]
                    }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("RenameProduct");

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
                    Results.NotFound(new { error = result.Error }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("SetProductActive");

        return endpoints;
    }

    private static IEndpointRouteBuilder MapWarehouseEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/warehouses");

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
                UseCaseStatus.Conflict => Results.Conflict(
                    new { error = result.Error }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("CreateWarehouse");

        group.MapGet("/", async (
            WarehouseService service,
            CancellationToken cancellationToken) =>
        {
            var warehouses = await service.ListAsync(cancellationToken);

            return Results.Ok(warehouses.Select(WarehouseResponse.From));
        })
        .WithName("ListWarehouses");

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
                    Results.NotFound(new { error = result.Error }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("GetWarehouse");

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
                    Results.NotFound(new { error = result.Error }),
                UseCaseStatus.Invalid => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["name"] = [result.Error ?? "Invalid name."]
                    }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("RenameWarehouse");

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
                    Results.NotFound(new { error = result.Error }),
                _ => Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError)
            };
        })
        .WithName("SetWarehouseActive");

        return endpoints;
    }
}