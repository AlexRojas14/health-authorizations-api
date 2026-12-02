using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Infrastructure.Persistence.Seed;

/// <summary>
/// Initial catalog data shipped with the migrations so the API can be exercised
/// right after the database is created. All names and documents are fictitious.
/// Anonymous objects are used because EF Core seeding sets private members directly.
/// </summary>
internal static class SeedData
{
    public const int ConsultationId = 1;
    public const int EmergencyId = 2;
    public const int HospitalizationId = 3;
    public const int LaboratoryServiceId = 4;
    public const int ImagingId = 5;
    public const int MedicationId = 6;

    public const int PhysicianTypeId = 1;
    public const int PharmacyTypeId = 2;
    public const int ClinicTypeId = 3;
    public const int LaboratoryTypeId = 4;

    public static readonly object[] ServiceTypes =
    [
        new { Id = ConsultationId, Code = "CONS", Name = "Consulta", IsActive = true },
        new { Id = EmergencyId, Code = "EMER", Name = "Emergencia", IsActive = true },
        new { Id = HospitalizationId, Code = "HOSP", Name = "Hospitalización", IsActive = true },
        new { Id = LaboratoryServiceId, Code = "LAB", Name = "Laboratorio", IsActive = true },
        new { Id = ImagingId, Code = "IMG", Name = "Imágenes", IsActive = true },
        new { Id = MedicationId, Code = "MED", Name = "Medicamentos", IsActive = true },
    ];

    public static readonly object[] ProviderTypes =
    [
        new { Id = PhysicianTypeId, Code = "PHY", Name = "Médico", IsActive = true },
        new { Id = PharmacyTypeId, Code = "PHA", Name = "Farmacia", IsActive = true },
        new { Id = ClinicTypeId, Code = "CLI", Name = "Clínica", IsActive = true },
        new { Id = LaboratoryTypeId, Code = "LAB", Name = "Laboratorio", IsActive = true },
    ];

    /// <summary>Service types each provider type is allowed to authorize.</summary>
    public static readonly object[] ProviderTypeServiceTypes =
    [
        new { ProviderTypeId = PhysicianTypeId, ServiceTypeId = ConsultationId },
        new { ProviderTypeId = PharmacyTypeId, ServiceTypeId = MedicationId },
        new { ProviderTypeId = ClinicTypeId, ServiceTypeId = ConsultationId },
        new { ProviderTypeId = ClinicTypeId, ServiceTypeId = EmergencyId },
        new { ProviderTypeId = ClinicTypeId, ServiceTypeId = HospitalizationId },
        new { ProviderTypeId = ClinicTypeId, ServiceTypeId = LaboratoryServiceId },
        new { ProviderTypeId = ClinicTypeId, ServiceTypeId = ImagingId },
        new { ProviderTypeId = LaboratoryTypeId, ServiceTypeId = LaboratoryServiceId },
        new { ProviderTypeId = LaboratoryTypeId, ServiceTypeId = ImagingId },
    ];

    public static readonly object[] Providers =
    [
        new { Id = 1, Code = "PRV-001", Name = "Dr. Juan Martínez", ProviderTypeId = PhysicianTypeId, IsActive = true },
        new { Id = 2, Code = "PRV-002", Name = "Dra. Carmen Reyes", ProviderTypeId = PhysicianTypeId, IsActive = true },
        new { Id = 3, Code = "PRV-003", Name = "Farmacia Central", ProviderTypeId = PharmacyTypeId, IsActive = true },
        new { Id = 4, Code = "PRV-004", Name = "Farmacia La Salud", ProviderTypeId = PharmacyTypeId, IsActive = true },
        new { Id = 5, Code = "PRV-005", Name = "Clínica Santa Lucía", ProviderTypeId = ClinicTypeId, IsActive = true },
        new { Id = 6, Code = "PRV-006", Name = "Centro Médico del Este", ProviderTypeId = ClinicTypeId, IsActive = true },
        new { Id = 7, Code = "PRV-007", Name = "Hospital Metropolitano", ProviderTypeId = ClinicTypeId, IsActive = true },
        new { Id = 8, Code = "PRV-008", Name = "Laboratorio Clínico Referencia", ProviderTypeId = LaboratoryTypeId, IsActive = true },
        new { Id = 9, Code = "PRV-009", Name = "Laboratorio Diagnóstico Integral", ProviderTypeId = LaboratoryTypeId, IsActive = true },
        new { Id = 10, Code = "PRV-010", Name = "Clínica Cerrada (inactiva)", ProviderTypeId = ClinicTypeId, IsActive = false },
    ];

    public static readonly object[] Intermediaries =
    [
        new { Id = 1, Code = "INT-001", Name = "Corredores del Caribe", DocumentNumber = "130000001", IsActive = true },
        new { Id = 2, Code = "INT-002", Name = "Asesores Médicos Asociados", DocumentNumber = "130000002", IsActive = true },
        new { Id = 3, Code = "INT-003", Name = "Corredora Nacional de Seguros", DocumentNumber = "130000003", IsActive = true },
    ];

    public static readonly object[] Policyholders =
    [
        new { Id = 1, Code = "POL-001", Name = "Constructora Horizonte SRL", TaxId = "101000001", IntermediaryId = (int?)1, IsActive = true },
        new { Id = 2, Code = "POL-002", Name = "Alimentos del Valle SA", TaxId = "101000002", IntermediaryId = (int?)1, IsActive = true },
        new { Id = 3, Code = "POL-003", Name = "Tecnologías Integradas SRL", TaxId = "101000003", IntermediaryId = (int?)2, IsActive = true },
        new { Id = 4, Code = "POL-004", Name = "Colegio San Martín", TaxId = "101000004", IntermediaryId = (int?)3, IsActive = true },
        new { Id = 5, Code = "POL-005", Name = "Cliente Directo SRL", TaxId = "101000005", IntermediaryId = (int?)null, IsActive = true },
    ];

    public static readonly object[] Affiliates = BuildAffiliates();

    public static readonly object[] CostSharingPolicies =
    [
        new
        {
            Id = 1,
            InsurerPercentage = Percentage.Create(70m),
            ValidFrom = new DateOnly(2020, 1, 1),
            ValidTo = (DateOnly?)null,
            ServiceTypeId = (int?)null,
        },
    ];

    /// <summary>20 affiliates spread across the policyholders; the last one is inactive.</summary>
    private static object[] BuildAffiliates()
    {
        string[] firstNames =
        [
            "Ana", "Luis", "María", "Carlos", "Rosa", "José", "Laura", "Pedro", "Carmen", "Miguel",
            "Elena", "Jorge", "Isabel", "Rafael", "Lucía", "Andrés", "Patricia", "Fernando", "Sofía", "Ramón",
        ];
        string[] lastNames =
        [
            "Pérez", "García", "Rodríguez", "Martínez", "Gómez", "Díaz", "Hernández", "Jiménez", "Torres", "Ramírez",
            "Castillo", "Morales", "Reyes", "Vargas", "Santana", "Rosario", "Medina", "Guzmán", "Peña", "Batista",
        ];

        return [.. Enumerable.Range(1, firstNames.Length).Select(i => (object)new
        {
            Id = i,
            AffiliateNumber = $"AF-{i:D6}",
            DocumentNumber = $"402{i:D8}",
            FirstName = firstNames[i - 1],
            LastName = lastNames[i - 1],
            BirthDate = new DateOnly(1960 + (i * 2), (i % 12) + 1, (i % 27) + 1),
            PolicyholderId = ((i - 1) % 5) + 1,
            IsActive = i != firstNames.Length,
        })];
    }
}
