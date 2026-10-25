
using ForgeStock.Domain.Common;
using ForgeStock.Domain.Entities;

namespace ForgeStock.Domain.Tests;

public sealed class StockMovementTests
{
    private static StockMovement CreateMovement(
        StockMovementType type = StockMovementType.Receipt,
        decimal delta = 10m,
        Guid? relatedWarehouseId = null)
    {
        return new StockMovement(
            Guid.NewGuid(),
            Guid.NewGuid(),
            type,
            delta,
            " REF-1001 ",
            Guid.NewGuid(),
            relatedWarehouseId);
    }

    [Fact]
    public void Constructor_CreatesReceiptMovement()
    {
        var productId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        var movement = new StockMovement(
            productId,
            warehouseId,
            StockMovementType.Receipt,
            10m,
            " REF-1001 ",
            operationId);

        Assert.NotEqual(Guid.Empty, movement.Id);
        Assert.Equal(productId, movement.ProductId);
        Assert.Equal(warehouseId, movement.WarehouseId);
        Assert.Equal(StockMovementType.Receipt, movement.Type);
        Assert.Equal(10m, movement.QuantityDelta);
        Assert.Equal("REF-1001", movement.Reference);
        Assert.Equal(operationId, movement.OperationId);
        Assert.Null(movement.RelatedWarehouseId);
        Assert.NotEqual(default, movement.OccurredAtUtc);
    }

    [Fact]
    public void Constructor_RejectsEmptyProductId()
    {
        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.Empty,
                Guid.NewGuid(),
                StockMovementType.Receipt,
                1m,
                "REF-1",
                Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_RejectsEmptyWarehouseId()
    {
        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                Guid.Empty,
                StockMovementType.Receipt,
                1m,
                "REF-1",
                Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_RejectsEmptyOperationId()
    {
        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                Guid.NewGuid(),
                StockMovementType.Receipt,
                1m,
                "REF-1",
                Guid.Empty));
    }

    [Fact]
    public void Constructor_RejectsInvalidMovementType()
    {
        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                Guid.NewGuid(),
                (StockMovementType)999,
                1m,
                "REF-1",
                Guid.NewGuid()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1.0001)]
    public void Constructor_RejectsInvalidQuantityDelta(decimal delta)
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(delta: delta));
    }

    [Fact]
    public void Constructor_RejectsNegativeReceipt()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.Receipt,
                -1m));
    }

    [Fact]
    public void Constructor_RejectsPositiveShipment()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.Shipment,
                1m));
    }

    [Fact]
    public void Constructor_RejectsPositiveTransferOut()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.TransferOut,
                1m,
                Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_RejectsNegativeTransferIn()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.TransferIn,
                -1m,
                Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_AllowsNegativeAdjustment()
    {
        var movement = CreateMovement(
            StockMovementType.Adjustment,
            -2.5m);

        Assert.Equal(-2.5m, movement.QuantityDelta);
    }

    [Fact]
    public void Constructor_AllowsThreeDecimalPlaces()
    {
        var movement = CreateMovement(delta: 1.125m);

        Assert.Equal(1.125m, movement.QuantityDelta);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankReference(string reference)
    {
        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                Guid.NewGuid(),
                StockMovementType.Receipt,
                1m,
                reference,
                Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_RejectsOverlongReference()
    {
        var reference = new string(
            'A',
            StockMovement.MaxReferenceLength + 1);

        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                Guid.NewGuid(),
                StockMovementType.Receipt,
                1m,
                reference,
                Guid.NewGuid()));
    }

    [Fact]
    public void TransferOut_RequiresRelatedWarehouse()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.TransferOut,
                -5m));
    }

    [Fact]
    public void TransferIn_RequiresRelatedWarehouse()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.TransferIn,
                5m));
    }

    [Fact]
    public void Transfer_RejectsSameWarehouse()
    {
        var warehouseId = Guid.NewGuid();

        Assert.Throws<DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                warehouseId,
                StockMovementType.TransferOut,
                -5m,
                "TRANSFER-1",
                Guid.NewGuid(),
                warehouseId));
    }

    [Fact]
    public void NonTransfer_RejectsRelatedWarehouse()
    {
        Assert.Throws<DomainException>(() =>
            CreateMovement(
                StockMovementType.Receipt,
                5m,
                Guid.NewGuid()));
    }

    [Fact]
    public void TransferOut_StoresRelatedWarehouseAndOperationId()
    {
        var sourceWarehouseId = Guid.NewGuid();
        var destinationWarehouseId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        var movement = new StockMovement(
            Guid.NewGuid(),
            sourceWarehouseId,
            StockMovementType.TransferOut,
            -5m,
            "TRANSFER-1",
            operationId,
            destinationWarehouseId);

        Assert.Equal(sourceWarehouseId, movement.WarehouseId);
        Assert.Equal(destinationWarehouseId, movement.RelatedWarehouseId);
        Assert.Equal(operationId, movement.OperationId);
        Assert.Equal(-5m, movement.QuantityDelta);
    }

    [Fact]
    public void Constructor_TrimsAndStoresActorId()
    {
        var movement = new StockMovement(
            Guid.NewGuid(),
            Guid.NewGuid(),
            StockMovementType.Receipt,
            5m,
            "PO-100",
            Guid.NewGuid(),
            actorId: "  test-actor-123  ");

        Assert.Equal("test-actor-123", movement.ActorId);
    }

    [Fact]
    public void Constructor_AllowsMissingActorIdForHistoricalCompatibility()
    {
        var movement = new StockMovement(
            Guid.NewGuid(),
            Guid.NewGuid(),
            StockMovementType.Receipt,
            5m,
            "PO-101",
            Guid.NewGuid());

        Assert.Null(movement.ActorId);
    }

    [Fact]
    public void Constructor_RejectsActorIdLongerThanMaximum()
    {
        var actorId = new string(
            'a',
            StockMovement.MaxActorIdLength + 1);

        Assert.Throws<ForgeStock.Domain.Common.DomainException>(() =>
            new StockMovement(
                Guid.NewGuid(),
                Guid.NewGuid(),
                StockMovementType.Receipt,
                5m,
                "PO-102",
                Guid.NewGuid(),
                actorId: actorId));
    }
}
