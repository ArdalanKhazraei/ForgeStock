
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

    // EF Core can use this constructor when materializing an entity.
    private Product()
    {
    }

    public Product(string sku, string name)
    {
        Id = Guid.NewGuid();
        Sku = NormalizeSku(sku);
        Name = NormalizeName(name);
        IsActive = true;
    }

    public void Rename(string name)
    {
        Name = NormalizeName(name);
    }

    public void Deactivate()
    {
        IsActive = false;
    }

    public void Reactivate()
    {
        IsActive = true;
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
