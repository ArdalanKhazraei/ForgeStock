using ForgeStock.Domain.Common;

namespace ForgeStock.Domain.Entities;

public sealed class Product
{
    public const int MaxSkuLength = 64;
    public const int MaxNameLength = 200;

    public Guid Id { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public decimal ReorderLevel { get; private set; }
    public decimal StandardUnitCost { get; private set; }

    private Product()
    {
    }

    public Product(
        string sku,
        string name,
        decimal reorderLevel = 0m,
        decimal standardUnitCost = 0m)
    {
        Id = Guid.NewGuid();
        Sku = NormalizeSku(sku);
        Name = NormalizeName(name);
        SetStockPolicyValues(reorderLevel, standardUnitCost);
        IsActive = true;
    }

    public void Rename(string name) => Name = NormalizeName(name);

    public void UpdateStockPolicy(
        decimal reorderLevel,
        decimal standardUnitCost)
    {
        SetStockPolicyValues(reorderLevel, standardUnitCost);
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    private void SetStockPolicyValues(
        decimal reorderLevel,
        decimal standardUnitCost)
    {
        if (reorderLevel < 0m)
        {
            throw new DomainException(
                "Reorder level cannot be negative.");
        }

        if (reorderLevel != decimal.Round(reorderLevel, 3))
        {
            throw new DomainException(
                "Reorder level cannot have more than 3 decimal places.");
        }

        if (standardUnitCost < 0m)
        {
            throw new DomainException(
                "Standard unit cost cannot be negative.");
        }

        if (standardUnitCost != decimal.Round(standardUnitCost, 4))
        {
            throw new DomainException(
                "Standard unit cost cannot have more than 4 decimal places.");
        }

        ReorderLevel = reorderLevel;
        StandardUnitCost = standardUnitCost;
    }

    private static string NormalizeSku(string sku)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            throw new DomainException("Product SKU is required.");
        }

        var normalized = sku.Trim().ToUpperInvariant();

        if (normalized.Length > MaxSkuLength)
        {
            throw new DomainException(
                $"Product SKU cannot exceed {MaxSkuLength} characters.");
        }

        return normalized;
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Product name is required.");
        }

        var normalized = name.Trim();

        if (normalized.Length > MaxNameLength)
        {
            throw new DomainException(
                $"Product name cannot exceed {MaxNameLength} characters.");
        }

        return normalized;
    }
}
