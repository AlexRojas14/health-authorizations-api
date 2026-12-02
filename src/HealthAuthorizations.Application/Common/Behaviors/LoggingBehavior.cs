using System.Diagnostics;
using FluentValidation;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace HealthAuthorizations.Application.Common.Behaviors;

/// <summary>
/// Logs every use case with its duration. Expected business outcomes (validation,
/// rules, not found, conflicts) are warnings; anything else is an error.
/// Request payloads are not logged because they contain personal data.
/// </summary>
internal sealed partial class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var start = Stopwatch.GetTimestamp();

        try
        {
            var response = await next(cancellationToken);
            LogHandled(requestName, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            return response;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            LogRejected(requestName, ex.GetType().Name, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            LogFailed(ex, requestName, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            throw;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is ValidationException or DomainException or NotFoundException or ConcurrencyConflictException
            or UniqueConstraintViolationException;

    [LoggerMessage(Level = LogLevel.Information, Message = "{RequestName} handled in {ElapsedMs:0.0} ms")]
    private partial void LogHandled(string requestName, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} rejected with {Reason} after {ElapsedMs:0.0} ms")]
    private partial void LogRejected(string requestName, string reason, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Error, Message = "{RequestName} failed after {ElapsedMs:0.0} ms")]
    private partial void LogFailed(Exception exception, string requestName, double elapsedMs);
}
