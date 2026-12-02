using System.Globalization;
using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Domain.Authorizations;

/// <summary>
/// Aggregate root for a health service authorization. Every change goes through
/// its methods, which enforce the business rules: at least one service, consistent
/// non-negative amounts, active participants and preserved history.
/// </summary>
public sealed class Authorization : AggregateRoot<long>, IAuditable
{
    public const int MaxServices = 50;

    private static readonly Dictionary<AuthorizationStatus, AuthorizationStatus[]> AllowedTransitions = new()
    {
        [AuthorizationStatus.Active] = [AuthorizationStatus.Inactive],
        [AuthorizationStatus.Inactive] = [],
    };

    private readonly List<AuthorizationDetail> _details = [];

    private Authorization()
    {
        Number = string.Empty;
        CreatedBy = string.Empty;
    }

    private Authorization(long id, string number)
        : base(id)
    {
        Number = number;
        Status = AuthorizationStatus.Active;
        CreatedBy = string.Empty;
    }

    /// <summary>Unique human-readable number, for example <c>AUT-2026-00000001</c>.</summary>
    public string Number { get; private set; }

    public int AffiliateId { get; private set; }

    public int ProviderId { get; private set; }

    /// <summary>Snapshot of the affiliate's policyholder at authorization time.</summary>
    public int PolicyholderId { get; private set; }

    /// <summary>Snapshot of the policyholder's intermediary at authorization time.</summary>
    public int? IntermediaryId { get; private set; }

    public DateOnly AuthorizationDate { get; private set; }

    public string? Diagnosis { get; private set; }

    public string? Notes { get; private set; }

    public AuthorizationStatus Status { get; private set; }

    public string? DeactivationReason { get; private set; }

    public DateTimeOffset? DeactivatedAt { get; private set; }

    public Money TotalClaimedAmount { get; private set; }

    public Money TotalInsurerAmount { get; private set; }

    public Money TotalAffiliateAmount { get; private set; }

    /// <summary>Key sent by the client to avoid duplicates caused by retries.</summary>
    public string? IdempotencyKey { get; private set; }

    public IReadOnlyCollection<AuthorizationDetail> Details => _details.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public string CreatedBy { get; private set; }

    public DateTimeOffset? ModifiedAt { get; private set; }

    public string? ModifiedBy { get; private set; }

    /// <summary>
    /// Registers a new authorization. The <c>id</c> comes from a database sequence
    /// before persisting, so the number and the events already include it.
    /// </summary>
    public static Authorization Create(
        long id,
        AuthorizationData data,
        ICostSharingPolicyResolver policyResolver,
        DateTimeOffset now,
        string? idempotencyKey = null)
    {
        var number = string.Create(CultureInfo.InvariantCulture, $"AUT-{now.Year}-{id:D8}");
        var authorization = new Authorization(id, number)
        {
            IdempotencyKey = Guard.Optional(idempotencyKey),
        };

        authorization.Apply(data, policyResolver, now);
        authorization.Raise(new AuthorizationCreated(
            id,
            number,
            authorization.AffiliateId,
            authorization.ProviderId,
            authorization.PolicyholderId,
            authorization.TotalClaimedAmount.Value,
            authorization.TotalInsurerAmount.Value,
            authorization.TotalAffiliateAmount.Value,
            now));

        return authorization;
    }

    /// <summary>Replaces the data and services. Only allowed while the authorization is active.</summary>
    public void Update(AuthorizationData data, ICostSharingPolicyResolver policyResolver, DateTimeOffset now)
    {
        if (Status != AuthorizationStatus.Active)
        {
            throw new DomainConflictException(
                ErrorCodes.InactiveAuthorization,
                "No se puede modificar una autorización inactiva.");
        }

        Apply(data, policyResolver, now);
        Raise(new AuthorizationUpdated(
            Id,
            Number,
            TotalClaimedAmount.Value,
            TotalInsurerAmount.Value,
            TotalAffiliateAmount.Value,
            now));
    }

    /// <summary>Changes the status following the allowed transitions. Authorizations are never deleted.</summary>
    public void ChangeStatus(AuthorizationStatus newStatus, string? reason, DateTimeOffset now)
    {
        if (!AllowedTransitions[Status].Contains(newStatus))
        {
            throw new DomainConflictException(
                ErrorCodes.InvalidStatusTransition,
                $"No se puede cambiar una autorización de '{Status}' a '{newStatus}'.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException(ErrorCodes.ReasonRequired, "Debe indicar el motivo del cambio de estado.");
        }

        var previousStatus = Status;
        Status = newStatus;

        if (newStatus == AuthorizationStatus.Inactive)
        {
            DeactivationReason = reason.Trim();
            DeactivatedAt = now;
        }

        Raise(new AuthorizationStatusChanged(Id, Number, previousStatus, newStatus, reason.Trim(), now));
    }

    private static void Validate(AuthorizationData data, DateTimeOffset now)
    {
        if (!data.Affiliate.IsActive)
        {
            throw new DomainException(ErrorCodes.InactiveAffiliate, "El afiliado no está activo.");
        }

        if (!data.Provider.IsActive)
        {
            throw new DomainException(ErrorCodes.InactiveProvider, "El prestador no está activo.");
        }

        if (data.AuthorizationDate > DateOnly.FromDateTime(now.Date))
        {
            throw new DomainException(ErrorCodes.FutureDate, "La fecha de autorización no puede ser futura.");
        }

        switch (data.Services.Count)
        {
            case 0:
                throw new DomainException(ErrorCodes.NoServices, "La autorización debe contener al menos un servicio.");
            case > MaxServices:
                throw new DomainException(
                    ErrorCodes.TooManyServices,
                    $"La autorización admite como máximo {MaxServices} servicios.");
        }
    }

    private static AuthorizationDetail CreateDetail(
        RequestedService service,
        ProviderType providerType,
        ICostSharingPolicyResolver policyResolver,
        DateOnly date)
    {
        if (!providerType.Allows(service.ServiceTypeId))
        {
            throw new DomainException(
                ErrorCodes.ServiceNotAllowed,
                $"El tipo de prestador '{providerType.Name}' no puede autorizar el tipo de servicio {service.ServiceTypeId}.");
        }

        if (service.ClaimedAmount <= 0)
        {
            throw new DomainException(ErrorCodes.InvalidClaimedAmount, "El monto reclamado debe ser mayor que cero.");
        }

        var split = policyResolver
            .Resolve(service.ServiceTypeId, date)
            .Split(Money.Create(service.ClaimedAmount));

        return new AuthorizationDetail(service.ServiceTypeId, service.Description, split);
    }

    private static Money Sum(IEnumerable<AuthorizationDetail> details, Func<AuthorizationDetail, Money> selector) =>
        details.Aggregate(Money.Zero, (total, detail) => total + selector(detail));

    /// <summary>
    /// Validates and builds everything first and only then mutates the aggregate,
    /// so a failure leaves the authorization untouched.
    /// </summary>
    private void Apply(AuthorizationData data, ICostSharingPolicyResolver policyResolver, DateTimeOffset now)
    {
        Validate(data, now);

        var policyholder = data.Affiliate.Policyholder
            ?? throw new InvalidOperationException("The affiliate's policyholder must be loaded.");
        var providerType = data.Provider.ProviderType
            ?? throw new InvalidOperationException("The provider type must be loaded.");

        var details = data.Services
            .Select(s => CreateDetail(s, providerType, policyResolver, data.AuthorizationDate))
            .ToList();

        AffiliateId = data.Affiliate.Id;
        ProviderId = data.Provider.Id;
        PolicyholderId = policyholder.Id;
        IntermediaryId = policyholder.IntermediaryId;
        AuthorizationDate = data.AuthorizationDate;
        Diagnosis = Guard.Optional(data.Diagnosis);
        Notes = Guard.Optional(data.Notes);

        _details.Clear();
        _details.AddRange(details);

        TotalClaimedAmount = Sum(details, d => d.ClaimedAmount);
        TotalInsurerAmount = Sum(details, d => d.InsurerAmount);
        TotalAffiliateAmount = Sum(details, d => d.AffiliateAmount);
    }
}
