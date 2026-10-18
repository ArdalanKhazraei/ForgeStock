
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Domain.Tests;

public sealed class WarehouseTests
{
    [Fact]
    public void Constructor_NormalizesCodeAndName()
    {
        var warehouse = new Warehouse("  wh-east  ", "  East Warehouse  ");

        Assert.Equal("WH-EAST", warehouse.Code);
        Assert.Equal("East Warehouse", warehouse.Name);
        Assert.True(warehouse.IsActive);
        Assert.NotEqual(Guid.Empty, warehouse.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankCode(string code)
    {
        Assert.Throws<DomainException>(
            () => new Warehouse(code, "East Warehouse"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankName(string name)
    {
        Assert.Throws<DomainException>(
            () => new Warehouse("WH-EAST", name));
    }

    [Fact]
    public void Constructor_RejectsCodeLongerThanMaximum()
    {
        var code = new string('A', Warehouse.MaxCodeLength + 1);

        Assert.Throws<DomainException>(
            () => new Warehouse(code, "East Warehouse"));
    }

    [Fact]
    public void Constructor_RejectsNameLongerThanMaximum()
    {
        var name = new string('A', Warehouse.MaxNameLength + 1);

        Assert.Throws<DomainException>(
            () => new Warehouse("WH-EAST", name));
    }

    [Fact]
    public void Rename_TrimsName()
    {
        var warehouse = new Warehouse("WH-EAST", "East Warehouse");

        warehouse.Rename("  Main Warehouse  ");

        Assert.Equal("Main Warehouse", warehouse.Name);
    }

    [Fact]
    public void Rename_RejectsBlankName()
    {
        var warehouse = new Warehouse("WH-EAST", "East Warehouse");

        Assert.Throws<DomainException>(
            () => warehouse.Rename(" "));
    }

    [Fact]
    public void DeactivateAndReactivate_ChangeActiveStatus()
    {
        var warehouse = new Warehouse("WH-EAST", "East Warehouse");

        warehouse.Deactivate();

        Assert.False(warehouse.IsActive);

        warehouse.Reactivate();

        Assert.True(warehouse.IsActive);
    }
}
