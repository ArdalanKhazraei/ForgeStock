using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Domain.Tests;

public sealed class ProductStockPolicyTests
{
    [Fact]
    public void Constructor_StoresValidStockPolicy()
    {
        var product = new Product(
            "sku-1",
            "Widget",
            reorderLevel: 12.125m,
            standardUnitCost: 3.4567m);

        Assert.Equal(12.125m, product.ReorderLevel);
        Assert.Equal(3.4567m, product.StandardUnitCost);
        Assert.Equal("SKU-1", product.Sku);
    }

    [Fact]
    public void Constructor_DefaultsStockPolicyToZero()
    {
        var product = new Product("SKU-1", "Widget");

        Assert.Equal(0m, product.ReorderLevel);
        Assert.Equal(0m, product.StandardUnitCost);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-0.001)]
    public void Constructor_RejectsNegativeReorderLevel(
        decimal reorderLevel)
    {
        Assert.Throws<DomainException>(
            () => new Product(
                "SKU-1", "Widget", reorderLevel, 1m));
    }

    [Fact]
    public void Constructor_RejectsReorderLevelWithExcessPrecision()
    {
        Assert.Throws<DomainException>(
            () => new Product(
                "SKU-1", "Widget", 1.2345m, 1m));
    }

    [Fact]
    public void Constructor_RejectsNegativeStandardUnitCost()
    {
        Assert.Throws<DomainException>(
            () => new Product(
                "SKU-1", "Widget", 1m, -0.0001m));
    }

    [Fact]
    public void Constructor_RejectsStandardUnitCostWithExcessPrecision()
    {
        Assert.Throws<DomainException>(
            () => new Product(
                "SKU-1", "Widget", 1m, 1.23456m));
    }

    [Fact]
    public void UpdateStockPolicy_UpdatesBothValues()
    {
        var product = new Product("SKU-1", "Widget", 5m, 2m);

        product.UpdateStockPolicy(8.125m, 4.5678m);

        Assert.Equal(8.125m, product.ReorderLevel);
        Assert.Equal(4.5678m, product.StandardUnitCost);
    }

    [Fact]
    public void UpdateStockPolicy_InvalidInputDoesNotChangeExistingValues()
    {
        var product = new Product("SKU-1", "Widget", 5m, 2m);

        Assert.Throws<DomainException>(
            () => product.UpdateStockPolicy(8m, -1m));

        Assert.Equal(5m, product.ReorderLevel);
        Assert.Equal(2m, product.StandardUnitCost);
    }
}
