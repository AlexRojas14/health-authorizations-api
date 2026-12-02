namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>Physician, pharmacy, clinic or laboratory that delivers the service.</summary>
public sealed class Provider : CatalogEntity
{
    private Provider()
    {
    }

    public Provider(int id, string code, string name, ProviderType providerType)
        : base(id, code, name)
    {
        ProviderType = providerType;
        ProviderTypeId = providerType.Id;
    }

    public int ProviderTypeId { get; private set; }

    public ProviderType? ProviderType { get; private set; }
}
