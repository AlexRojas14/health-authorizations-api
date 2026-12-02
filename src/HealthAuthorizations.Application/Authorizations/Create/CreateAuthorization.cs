using FluentValidation;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Common;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Authorizations.Create;

/// <summary>
/// Registers a new authorization. With an <see cref="IdempotencyKey"/>, repeating the
/// same request returns the authorization created the first time instead of a duplicate.
/// </summary>
public sealed record CreateAuthorizationCommand(
    int AffiliateId,
    int ProviderId,
    DateOnly AuthorizationDate,
    string? Diagnosis,
    string? Notes,
    IReadOnlyList<AuthorizationServiceInput> Services,
    string? IdempotencyKey = null) : IRequest<CreateAuthorizationResult>, IAuthorizationInput;

/// <param name="Authorization">The authorization.</param>
/// <param name="Created"><c>false</c> when it is the replay of an already processed request.</param>
public sealed record CreateAuthorizationResult(AuthorizationDetailDto Authorization, bool Created);

internal sealed class CreateAuthorizationValidator : AuthorizationInputValidator<CreateAuthorizationCommand>
{
    public CreateAuthorizationValidator()
    {
        RuleFor(x => x.IdempotencyKey).MaximumLength(100).WithName("clave de idempotencia");
    }
}

internal sealed class CreateAuthorizationHandler(
    IApplicationDbContext db,
    IAuthorizationIdGenerator idGenerator,
    AuthorizationDataLoader loader,
    AuthorizationReader reader,
    TimeProvider timeProvider) : IRequestHandler<CreateAuthorizationCommand, CreateAuthorizationResult>
{
    public async Task<CreateAuthorizationResult> Handle(
        CreateAuthorizationCommand request,
        CancellationToken cancellationToken)
    {
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();

        if (idempotencyKey is not null
            && await ReplayAsync(idempotencyKey, request, cancellationToken) is { } previous)
        {
            return previous;
        }

        var data = await loader.LoadAsync(request, cancellationToken);
        var policyResolver = await loader.LoadPolicyResolverAsync(cancellationToken);
        var id = await idGenerator.NextIdAsync(cancellationToken);

        var authorization = Authorization.Create(id, data, policyResolver, timeProvider.GetLocalNow(), idempotencyKey);
        db.Authorizations.Add(authorization);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException) when (idempotencyKey is not null)
        {
            // A concurrent request with the same key won the race: answer with its result.
            return await ReplayAsync(idempotencyKey, request, cancellationToken) ?? throw new InvalidOperationException(
                "The idempotency key was rejected but no authorization uses it.");
        }

        return new CreateAuthorizationResult(await ReadAsync(id, cancellationToken), Created: true);
    }

    private async Task<CreateAuthorizationResult?> ReplayAsync(
        string idempotencyKey,
        CreateAuthorizationCommand request,
        CancellationToken cancellationToken)
    {
        var existing = await db.Authorizations
            .AsNoTracking()
            .Include(a => a.Details)
            .FirstOrDefaultAsync(a => a.IdempotencyKey == idempotencyKey, cancellationToken);

        if (existing is null)
        {
            return null;
        }

        if (!IdempotentRequestMatcher.Matches(existing, request))
        {
            throw new DomainException(
                ApplicationErrorCodes.IdempotencyKeyReused,
                "La clave de idempotencia ya fue utilizada con datos diferentes.");
        }

        return new CreateAuthorizationResult(await ReadAsync(existing.Id, cancellationToken), Created: false);
    }

    private async Task<AuthorizationDetailDto> ReadAsync(long id, CancellationToken cancellationToken) =>
        await reader.FindAsync(id, cancellationToken) ?? throw new NotFoundException("la autorización", id);
}

/// <summary>
/// Decides whether a repeated idempotency key carries the same request. Only the
/// client's input is compared; calculated amounts may legitimately differ if the
/// cost policy changed in between.
/// </summary>
internal static class IdempotentRequestMatcher
{
    public static bool Matches(Authorization existing, IAuthorizationInput request) =>
        existing.AffiliateId == request.AffiliateId
        && existing.ProviderId == request.ProviderId
        && existing.AuthorizationDate == request.AuthorizationDate
        && Normalize(existing.Diagnosis) == Normalize(request.Diagnosis)
        && Normalize(existing.Notes) == Normalize(request.Notes)
        && existing.Details
            .Select(d => (d.ServiceTypeId, Description: d.Description.Trim(), d.ClaimedAmount.Value))
            .Order()
            .SequenceEqual(request.Services
                .Select(s => (s.ServiceTypeId, Description: s.Description.Trim(), Value: s.ClaimedAmount))
                .Order());

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
