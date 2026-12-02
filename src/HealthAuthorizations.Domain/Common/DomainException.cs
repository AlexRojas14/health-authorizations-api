namespace HealthAuthorizations.Domain.Common;

/// <summary>
/// A business rule was violated. <see cref="Code"/> is stable so clients can
/// react to it without depending on the (localized) message.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

/// <summary>
/// The operation is not valid for the current state of the resource
/// (for example, updating an inactive authorization).
/// </summary>
public sealed class DomainConflictException : DomainException
{
    public DomainConflictException(string code, string message)
        : base(code, message)
    {
    }
}
