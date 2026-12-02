namespace HealthAuthorizations.Application.Common;

/// <summary>Error codes raised by the use cases (domain codes live in <c>ErrorCodes</c>).</summary>
public static class ApplicationErrorCodes
{
    public const string AffiliateNotFound = "AFFILIATE_NOT_FOUND";
    public const string ProviderNotFound = "PROVIDER_NOT_FOUND";
    public const string ServiceTypeNotFound = "SERVICE_TYPE_NOT_FOUND";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
}
