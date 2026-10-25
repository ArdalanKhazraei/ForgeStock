
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Domain.Tests;

public sealed class StockReservationTests
{
    private static StockReservation CreateReservation(
        decimal quantity = 5m,
        string reference = "ORDER-1001")
    {
        return new StockReservation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            quantity,
            reference);
    }

    [Fact]
    public void Constructor_CreatesActiveReservation()
    {
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        var reservation = new StockReservation(
            productId,
            warehouseId,
            5m,
            " ORDER-1001 ");

        Assert.NotEqual(Guid.Empty, reservation.Id);
        Assert.Equal(productId, reservation.ProductId);
        Assert.Equal(warehouseId, reservation.WarehouseId);
        Assert.Equal(5m, reservation.Quantity);
        Assert.Equal("ORDER-1001", reservation.Reference);
        Assert.Equal(StockReservationStatus.Active, reservation.Status);
        Assert.NotEqual(default, reservation.CreatedAtUtc);
        Assert.Null(reservation.CompletedAtUtc);
    }

    [Fact]
    public void Constructor_RejectsEmptyProductId()
    {
        Assert.Throws<DomainException>(() =>
            new StockReservation(
                Guid.Empty,
                Guid.NewGuid(),
                5m,
                "ORDER-1001"));
    }

    [Fact]
    public void Constructor_RejectsEmptyWarehouseId()
    {
        Assert.Throws<DomainException>(() =>
            new StockReservation(
                Guid.NewGuid(),
                Guid.Empty,
                5m,
                "ORDER-1001"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_RejectsNonPositiveQuantity(decimal quantity)
    {
        Assert.Throws<DomainException>(() =>
            new StockReservation(
                Guid.NewGuid(),
                Guid.NewGuid(),
                quantity,
                "ORDER-1001"));
    }

    [Fact]
    public void Constructor_RejectsExcessiveDecimalPrecision()
    {
        Assert.Throws<DomainException>(() =>
            new StockReservation(
                Guid.NewGuid(),
                Guid.NewGuid(),
                1.0001m,
                "ORDER-1001"));
    }

    [Fact]
    public void Constructor_AllowsThreeDecimalPlaces()
    {
        var reservation = CreateReservation(quantity: 1.125m);

        Assert.Equal(1.125m, reservation.Quantity);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankReference(string reference)
    {
        Assert.Throws<DomainException>(() =>
            new StockReservation(
                Guid.NewGuid(),
                Guid.NewGuid(),
                5m,
                reference));
    }

    [Fact]
    public void Constructor_RejectsOverlongReference()
    {
        var reference = new string(
            'A',
            StockReservation.MaxReferenceLength + 1);

        Assert.Throws<DomainException>(() =>
            new StockReservation(
                Guid.NewGuid(),
                Guid.NewGuid(),
                5m,
                reference));
    }

    [Fact]
    public void Fulfill_ChangesStatusAndSetsCompletionTime()
    {
        var reservation = CreateReservation();

        reservation.Fulfill();

        Assert.Equal(
            StockReservationStatus.Fulfilled,
            reservation.Status);

        Assert.NotNull(reservation.CompletedAtUtc);
    }

    [Fact]
    public void Cancel_ChangesStatusAndSetsCompletionTime()
    {
        var reservation = CreateReservation();

        reservation.Cancel();

        Assert.Equal(
            StockReservationStatus.Cancelled,
            reservation.Status);

        Assert.NotNull(reservation.CompletedAtUtc);
    }

    [Fact]
    public void Fulfill_CannotBeCalledTwice()
    {
        var reservation = CreateReservation();

        reservation.Fulfill();

        var completedAt = reservation.CompletedAtUtc;

        Assert.Throws<DomainException>(
            () => reservation.Fulfill());

        Assert.Equal(
            StockReservationStatus.Fulfilled,
            reservation.Status);

        Assert.Equal(completedAt, reservation.CompletedAtUtc);
    }

    [Fact]
    public void Cancel_CannotBeCalledTwice()
    {
        var reservation = CreateReservation();

        reservation.Cancel();

        var completedAt = reservation.CompletedAtUtc;

        Assert.Throws<DomainException>(
            () => reservation.Cancel());

        Assert.Equal(
            StockReservationStatus.Cancelled,
            reservation.Status);

        Assert.Equal(completedAt, reservation.CompletedAtUtc);
    }

    [Fact]
    public void Fulfill_CannotBeCalledAfterCancellation()
    {
        var reservation = CreateReservation();

        reservation.Cancel();

        Assert.Throws<DomainException>(
            () => reservation.Fulfill());

        Assert.Equal(
            StockReservationStatus.Cancelled,
            reservation.Status);
    }

    [Fact]
    public void Cancel_CannotBeCalledAfterFulfillment()
    {
        var reservation = CreateReservation();

        reservation.Fulfill();

        Assert.Throws<DomainException>(
            () => reservation.Cancel());

        Assert.Equal(
            StockReservationStatus.Fulfilled,
            reservation.Status);
    }

    [Fact]
    public void Constructor_StoresCreationActor()
    {
        var reservation = new StockReservation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            3m,
            "ORDER-100",
            "actor-creator");

        Assert.Equal(
            "actor-creator",
            reservation.CreatedByActorId);

        Assert.Null(reservation.CompletedByActorId);
    }

    [Fact]
    public void Fulfill_StoresCompletionActor()
    {
        var reservation = new StockReservation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            3m,
            "ORDER-101",
            "actor-creator");

        reservation.Fulfill("actor-fulfiller");

        Assert.Equal(
            StockReservationStatus.Fulfilled,
            reservation.Status);

        Assert.Equal(
            "actor-creator",
            reservation.CreatedByActorId);

        Assert.Equal(
            "actor-fulfiller",
            reservation.CompletedByActorId);

        Assert.NotNull(reservation.CompletedAtUtc);
    }

    [Fact]
    public void Cancel_StoresCompletionActor()
    {
        var reservation = new StockReservation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            3m,
            "ORDER-102",
            "actor-creator");

        reservation.Cancel("actor-canceller");

        Assert.Equal(
            StockReservationStatus.Cancelled,
            reservation.Status);

        Assert.Equal(
            "actor-canceller",
            reservation.CompletedByActorId);
    }

    [Fact]
    public void Fulfill_WithoutActor_RemainsCompatible()
    {
        var reservation = new StockReservation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            3m,
            "ORDER-103");

        reservation.Fulfill();

        Assert.Null(reservation.CreatedByActorId);
        Assert.Null(reservation.CompletedByActorId);
    }
}
