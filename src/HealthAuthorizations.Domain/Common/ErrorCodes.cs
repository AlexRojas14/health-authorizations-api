namespace HealthAuthorizations.Domain.Common;

/// <summary>Business error codes exposed in API responses.</summary>
public static class ErrorCodes
{
    public const string RequiredField = "REQUIRED_FIELD";
    public const string NegativeAmount = "NEGATIVE_AMOUNT";
    public const string AmountExceedsMaximum = "AMOUNT_EXCEEDS_MAXIMUM";
    public const string InvalidAmountPrecision = "INVALID_AMOUNT_PRECISION";
    public const string InvalidClaimedAmount = "INVALID_CLAIMED_AMOUNT";
    public const string InvalidPercentage = "INVALID_PERCENTAGE";
    public const string InvalidValidityPeriod = "INVALID_VALIDITY_PERIOD";
    public const string NoCostSharingPolicy = "NO_COST_SHARING_POLICY";
    public const string FutureDate = "FUTURE_DATE";
    public const string InactiveAffiliate = "INACTIVE_AFFILIATE";
    public const string InactiveProvider = "INACTIVE_PROVIDER";
    public const string NoServices = "NO_SERVICES";
    public const string TooManyServices = "TOO_MANY_SERVICES";
    public const string ServiceNotAllowed = "SERVICE_NOT_ALLOWED";
    public const string InactiveAuthorization = "INACTIVE_AUTHORIZATION";
    public const string InvalidStatusTransition = "INVALID_STATUS_TRANSITION";
    public const string ReasonRequired = "REASON_REQUIRED";
}
