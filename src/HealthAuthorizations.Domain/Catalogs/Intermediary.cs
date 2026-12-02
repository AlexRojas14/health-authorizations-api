using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>Broker who manages a policyholder's contract with the insurer.</summary>
public sealed class Intermediary : CatalogEntity
{
    private Intermediary()
    {
        DocumentNumber = string.Empty;
    }

    public Intermediary(int id, string code, string name, string documentNumber)
        : base(id, code, name)
    {
        DocumentNumber = Guard.Required(documentNumber, nameof(DocumentNumber));
    }

    public string DocumentNumber { get; private set; }
}
