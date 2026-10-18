
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Domain.Tests;

public sealed class InventoryBalanceTests
{
    private static InventoryBalance CreateBalance()
    {
        return new InventoryBalance(
            Guid.NewGuid(),
            Guid.NewGuid());
    }

    [Fact]
    public void Constructor_CreatesEmptyBalance()
    {
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        var balance = new InventoryBalance(productId, warehouseId);

        Assert.NotEqual(Guid.Empty, balance.Id);
        Assert.Equal(productId, balance.ProductId);
        Assert.Equal(warehouseId, balance.WarehouseId);
        Assert.Equal(0m, balance.OnHandQuantity);
        Assert.Equal(0m, balance.ReservedQuantity);
        Assert.Equal(0m, balance.AvailableQuantity);
    }

    [Fact]
    public void Constructor_RejectsEmptyProductId()
    {
        Assert.Throws<DomainException>(
            () => new InventoryBalance(Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_RejectsEmptyWarehouseId()
    {
        Assert.Throws<DomainException>(
            () => new InventoryBalance(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void ReceiveStock_IncreasesOnHandAndAvailable()
    {
        var balance = CreateBalance();

        balance.ReceiveStock(100m);

        Assert.Equal(100m, balance.OnHandQuantity);
        Assert.Equal(0m, balance.ReservedQuantity);
        Assert.Equal(100m, balance.AvailableQuantity);
    }

    [Fact]
    public void ReserveStock_ReducesAvailableWithoutChangingOnHand()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(100m);

        balance.ReserveStock(30m);

        Assert.Equal(100m, balance.OnHandQuantity);
        Assert.Equal(30m, balance.ReservedQuantity);
        Assert.Equal(70m, balance.AvailableQuantity);
    }

    [Fact]
    public void ReleaseReservation_IncreasesAvailable()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(100m);
        balance.ReserveStock(30m);

        balance.ReleaseReservation(10m);

        Assert.Equal(100m, balance.OnHandQuantity);
        Assert.Equal(20m, balance.ReservedQuantity);
        Assert.Equal(80m, balance.AvailableQuantity);
    }

    [Fact]
    public void ShipStock_DecreasesOnHandAndAvailable()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(100m);
        balance.ReserveStock(30m);

        balance.ShipStock(20m);

        Assert.Equal(80m, balance.OnHandQuantity);
        Assert.Equal(30m, balance.ReservedQuantity);
        Assert.Equal(50m, balance.AvailableQuantity);
    }

    [Fact]
    public void FulfillReservation_DecreasesOnHandAndReserved()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(100m);
        balance.ReserveStock(30m);

        balance.FulfillReservation(10m);

        Assert.Equal(90m, balance.OnHandQuantity);
        Assert.Equal(20m, balance.ReservedQuantity);
        Assert.Equal(70m, balance.AvailableQuantity);
    }

    [Fact]
    public void ReserveStock_RejectsInsufficientAvailableStock()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(10m);

        Assert.Throws<DomainException>(
            () => balance.ReserveStock(11m));

        Assert.Equal(10m, balance.OnHandQuantity);
        Assert.Equal(0m, balance.ReservedQuantity);
        Assert.Equal(10m, balance.AvailableQuantity);
    }

    [Fact]
    public void ShipStock_CannotConsumeReservedStock()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(10m);
        balance.ReserveStock(7m);

        Assert.Throws<DomainException>(
            () => balance.ShipStock(4m));

        Assert.Equal(10m, balance.OnHandQuantity);
        Assert.Equal(7m, balance.ReservedQuantity);
        Assert.Equal(3m, balance.AvailableQuantity);
    }

    [Fact]
    public void ReleaseReservation_RejectsExcessQuantity()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(10m);
        balance.ReserveStock(3m);

        Assert.Throws<DomainException>(
            () => balance.ReleaseReservation(4m));

        Assert.Equal(3m, balance.ReservedQuantity);
    }

    [Fact]
    public void FulfillReservation_RejectsExcessQuantity()
    {
        var balance = CreateBalance();
        balance.ReceiveStock(10m);
        balance.ReserveStock(3m);

        Assert.Throws<DomainException>(
            () => balance.FulfillReservation(4m));

        Assert.Equal(10m, balance.OnHandQuantity);
        Assert.Equal(3m, balance.ReservedQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ReceiveStock_RejectsNonPositiveQuantity(decimal quantity)
    {
        var balance = CreateBalance();

        Assert.Throws<DomainException>(
            () => balance.ReceiveStock(quantity));

        Assert.Equal(0m, balance.OnHandQuantity);
    }

    [Fact]
    public void ReceiveStock_RejectsMoreThanThreeDecimalPlaces()
    {
        var balance = CreateBalance();

        Assert.Throws<DomainException>(
            () => balance.ReceiveStock(1.0001m));

        Assert.Equal(0m, balance.OnHandQuantity);
    }

    [Fact]
    public void ReceiveStock_AllowsFractionalQuantitiesToThreeDecimalPlaces()
    {
        var balance = CreateBalance();

        balance.ReceiveStock(1.125m);

        Assert.Equal(1.125m, balance.OnHandQuantity);
        Assert.Equal(1.125m, balance.AvailableQuantity);
    }
}
