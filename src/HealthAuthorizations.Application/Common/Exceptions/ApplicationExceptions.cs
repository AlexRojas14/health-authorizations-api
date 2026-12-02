namespace HealthAuthorizations.Application.Common.Exceptions;

/// <summary>The requested resource does not exist (HTTP 404).</summary>
public sealed class NotFoundException(string resource, object key)
    : Exception($"No se encontró {resource} con identificador '{key}'.")
{
    public string Resource { get; } = resource;

    public object Key { get; } = key;
}

/// <summary>
/// The resource was modified by someone else since the client read it
/// (optimistic concurrency, HTTP 412).
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("El recurso fue modificado por otro usuario. Vuelva a consultarlo y reintente la operación.")
    {
    }

    public ConcurrencyConflictException(Exception innerException)
        : base("El recurso fue modificado por otro usuario. Vuelva a consultarlo y reintente la operación.", innerException)
    {
    }
}

/// <summary>A unique constraint rejected the operation (HTTP 409). Raised by the persistence layer.</summary>
public sealed class UniqueConstraintViolationException(string message, Exception innerException)
    : Exception(message, innerException);
