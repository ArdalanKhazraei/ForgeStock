
using ForgeStock.Domain.Common;

namespace ForgeStock.Domain.Entities;

public sealed class Warehouse
{
    public const int MaxCodeLength = 46;
    public const int MaxNameLength = 200;

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    // EF Core can use this constructor when materializing an entity.
    private Warehouse()
    {
    }

    public Warehouse(string code, string name)
    {
        Id = Guid.NewGuid();
        Code = NormalizeCode(code);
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

    private static string NormalizeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new DomainException("Warehouse code is required.");
        }

        var normalized = code.Trim().ToUpperInvariant();

        if (normalized.Length > MaxCodeLength)
        {
            throw new DomainException(
                $"Warehouse code cannot exceed {MaxCodeLength} characters.");
        }

        return normalized;
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Warehouse name is required.");
        }

        var normalized = name.Trim();

        if (normalized.Length > MaxNameLength)
        {
            throw new DomainException(
                $"Warehouse name cannot exceed {MaxNameLength} characters.");
        }

        return normalized;
    }
}
