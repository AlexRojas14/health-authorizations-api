namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>Authorizable service: consultation, emergency, hospitalization, laboratory, imaging.</summary>
public sealed class ServiceType : CatalogEntity
{
    private ServiceType()
    {
    }

    public ServiceType(int id, string code, string name)
        : base(id, code, name)
    {
    }
}
