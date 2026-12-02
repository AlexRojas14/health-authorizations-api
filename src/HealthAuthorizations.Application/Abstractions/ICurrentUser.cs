namespace HealthAuthorizations.Application.Abstractions;

/// <summary>User executing the current request, used for auditing and authorization rules.</summary>
public interface ICurrentUser
{
    /// <summary>Name recorded in the audit columns; <c>system</c> when there is no authenticated user.</summary>
    string UserName { get; }
}
