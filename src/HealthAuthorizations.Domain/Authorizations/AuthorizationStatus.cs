namespace HealthAuthorizations.Domain.Authorizations;

/// <summary>
/// Lifecycle states. Adding a state means adding the value and its allowed
/// transitions in <see cref="Authorization"/>.
/// </summary>
public enum AuthorizationStatus
{
    Active = 1,
    Inactive = 2,
}
