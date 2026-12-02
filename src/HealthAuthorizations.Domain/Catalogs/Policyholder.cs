using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>Company or client that contracts the health plan for its affiliates.</summary>
public sealed class Policyholder : CatalogEntity
{
    private Policyholder()
    {
        TaxId = string.Empty;
    }

    public Policyholder(int id, string code, string name, string taxId, Intermediary? intermediary = null)
        : base(id, code, name)
    {
        TaxId = Guard.Required(taxId, nameof(TaxId));
        Intermediary = intermediary;
        IntermediaryId = intermediary?.Id;
    }

    /// <summary>Tax identification number (RNC).</summary>
    public string TaxId { get; private set; }

    public int? IntermediaryId { get; private set; }

    public Intermediary? Intermediary { get; private set; }
}
