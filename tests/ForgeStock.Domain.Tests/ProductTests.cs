
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Domain.Tests;

public sealed class ProductTests
{
    [Fact]
    public void Constructor_NormalizesSkuAndName()
    {
        var product = new Product("  ab-123  ", "  Widget  ");

        Assert.Equal("AB-123", product.Sku);
        Assert.Equal("Widget", product.Name);
        Assert.True(product.IsActive);
        Assert.NotEqual(Guid.Empty, product.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankSku(string sku)
    {
        Assert.Throws<DomainException>(
            () => new Product(sku, "Widget"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankName(string name)
    {
        Assert.Throws<DomainException>(
            () => new Product("AB-123", name));
    }

    [Fact]
    public void Constructor_RejectsSkuLongerThanMaximum()
    {
        var sku = new string('A', Product.MaxSkuLength + 1);

        Assert.Throws<DomainException>(
            () => new Product(sku, "Widget"));
    }

    [Fact]
    public void Constructor_RejectsNameLongerThanMaximum()
    {
        var name = new string('A', Product.MaxNameLength + 1);

        Assert.Throws<DomainException>(
            () => new Product("AB-123", name));
    }

    [Fact]
    public void Rename_TrimsName()
    {
        var product = new Product("AB-123", "Widget");

        product.Rename("  Updated Widget  ");

        Assert.Equal("Updated Widget", product.Name);
    }

    [Fact]
    public void Rename_RejectsBlankName()
    {
        var product = new Product("AB-123", "Widget");

        Assert.Throws<DomainException>(
            () => product.Rename(" "));
    }

    [Fact]
    public void DeactivateAndReactivate_ChangeActiveStatus()
    {
        var product = new Product("AB-123", "Widget");

        product.Deactivate();

        Assert.False(product.IsActive);

        product.Reactivate();

        Assert.True(product.IsActive);
    }
}
