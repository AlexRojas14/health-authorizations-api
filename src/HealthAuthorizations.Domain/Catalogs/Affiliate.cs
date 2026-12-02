using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.Catalogs;

/// <summary>Person covered by the health plan through a policyholder.</summary>
public sealed class Affiliate : Entity<int>
{
    private Affiliate()
    {
        AffiliateNumber = string.Empty;
        DocumentNumber = string.Empty;
        FirstName = string.Empty;
        LastName = string.Empty;
    }

    public Affiliate(
        int id,
        string affiliateNumber,
        string documentNumber,
        string firstName,
        string lastName,
        DateOnly birthDate,
        Policyholder policyholder)
        : base(id)
    {
        AffiliateNumber = Guard.Required(affiliateNumber, nameof(AffiliateNumber));
        DocumentNumber = Guard.Required(documentNumber, nameof(DocumentNumber));
        FirstName = Guard.Required(firstName, nameof(FirstName));
        LastName = Guard.Required(lastName, nameof(LastName));
        BirthDate = birthDate;
        Policyholder = policyholder;
        PolicyholderId = policyholder.Id;
        IsActive = true;
    }

    public string AffiliateNumber { get; private set; }

    public string DocumentNumber { get; private set; }

    public string FirstName { get; private set; }

    public string LastName { get; private set; }

    public DateOnly BirthDate { get; private set; }

    public int PolicyholderId { get; private set; }

    public Policyholder? Policyholder { get; private set; }

    public bool IsActive { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    public void Deactivate() => IsActive = false;
}
