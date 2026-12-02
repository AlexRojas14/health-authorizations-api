using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>Base for catalog entries identified by a unique business code.</summary>
public abstract class CatalogEntity : Entity<int>
{
    protected CatalogEntity()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    protected CatalogEntity(int id, string code, string name)
        : base(id)
    {
        Code = Guard.Required(code, nameof(Code));
        Name = Guard.Required(name, nameof(Name));
        IsActive = true;
    }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public bool IsActive { get; private set; }

    public void Deactivate() => IsActive = false;
}
