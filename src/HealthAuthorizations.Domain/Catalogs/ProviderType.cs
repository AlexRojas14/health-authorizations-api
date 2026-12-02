namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>
/// Kind of provider (physician, pharmacy, clinic, laboratory) and the
/// service types it is allowed to authorize.
/// </summary>
public sealed class ProviderType : CatalogEntity
{
    private readonly List<ServiceType> _allowedServices = [];

    private ProviderType()
    {
    }

    public ProviderType(int id, string code, string name)
        : base(id, code, name)
    {
    }

    public IReadOnlyCollection<ServiceType> AllowedServices => _allowedServices.AsReadOnly();

    public void AllowService(ServiceType serviceType)
    {
        if (!Allows(serviceType.Id))
        {
            _allowedServices.Add(serviceType);
        }
    }

    public bool Allows(int serviceTypeId) => _allowedServices.Exists(s => s.Id == serviceTypeId);
}
