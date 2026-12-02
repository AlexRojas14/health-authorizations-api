using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.UnitTests.Domain;

/// <summary>Sample catalogs and data shared by the domain tests.</summary>
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 10, 0, 0, TimeSpan.FromHours(-4));
    public static readonly DateOnly Today = DateOnly.FromDateTime(Now.Date);

    public static readonly ServiceType Consultation = new(1, "CONS", "Consulta");
    public static readonly ServiceType Emergency = new(2, "EMER", "Emergencia");
    public static readonly ServiceType Hospitalization = new(3, "HOSP", "Hospitalización");
    public static readonly ServiceType Laboratory = new(4, "LAB", "Laboratorio");

    public static ProviderType Clinic()
    {
        var type = new ProviderType(1, "CLI", "Clínica");
        type.AllowService(Consultation);
        type.AllowService(Emergency);
        type.AllowService(Hospitalization);
        type.AllowService(Laboratory);
        return type;
    }

    public static ProviderType Pharmacy() => new(2, "PHA", "Farmacia");

    public static Intermediary Intermediary() => new(7, "INT-01", "Corredora Andina", "131000001");

    public static Policyholder Policyholder(Intermediary? intermediary = null) =>
        new(5, "POL-01", "Empresa Ejemplo SRL", "101000001", intermediary ?? Intermediary());

    public static Affiliate Affiliate(Policyholder? policyholder = null) =>
        new(10, "AF-0001", "00100000001", "Ana", "Pérez", new DateOnly(1990, 5, 20), policyholder ?? Policyholder());

    public static Provider Provider(ProviderType? type = null) =>
        new(20, "PRV-01", "Clínica Central", type ?? Clinic());

    /// <summary>General 70/30 policy in force since 2020.</summary>
    public static CostSharingPolicy GeneralPolicy() =>
        new(1, Percentage.Create(70m), new DateOnly(2020, 1, 1));

    public static ICostSharingPolicyResolver Resolver(params CostSharingPolicy[] additional) =>
        new CostSharingPolicyResolver([GeneralPolicy(), .. additional]);

    public static AuthorizationData Data(
        Affiliate? affiliate = null,
        Provider? provider = null,
        DateOnly? date = null,
        IReadOnlyCollection<RequestedService>? services = null) =>
        new(
            affiliate ?? Affiliate(),
            provider ?? Provider(),
            date ?? Today,
            "Dolor abdominal",
            null,
            services ?? [new RequestedService(Consultation.Id, "Consulta general", 1000m)]);

    public static Authorization ValidAuthorization(long id = 42) =>
        Authorization.Create(id, Data(), Resolver(), Now);
}
