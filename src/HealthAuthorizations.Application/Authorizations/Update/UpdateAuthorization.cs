using FluentValidation;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Authorizations.Update;

/// <summary>
/// Replaces the data and services of an active authorization. <see cref="ExpectedVersion"/>
/// is the version the client read; the update is rejected if someone changed it since.
/// </summary>
public sealed record UpdateAuthorizationCommand(
    long Id,
    string ExpectedVersion,
    int AffiliateId,
    int ProviderId,
    DateOnly AuthorizationDate,
    string? Diagnosis,
    string? Notes,
    IReadOnlyList<AuthorizationServiceInput> Services) : IRequest<AuthorizationDetailDto>, IAuthorizationInput;

internal sealed class UpdateAuthorizationValidator : AuthorizationInputValidator<UpdateAuthorizationCommand>
{
    public UpdateAuthorizationValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ExpectedVersion).MustBeAVersion();
    }
}

internal sealed class UpdateAuthorizationHandler(
    IApplicationDbContext db,
    AuthorizationDataLoader loader,
    AuthorizationReader reader,
    TimeProvider timeProvider) : IRequestHandler<UpdateAuthorizationCommand, AuthorizationDetailDto>
{
    public async Task<AuthorizationDetailDto> Handle(UpdateAuthorizationCommand request, CancellationToken cancellationToken)
    {
        var authorization = await db.Authorizations
            .Include(a => a.Details)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("la autorización", request.Id);

        db.EnsureVersion(authorization, request.ExpectedVersion);

        var data = await loader.LoadAsync(request, cancellationToken);
        var policyResolver = await loader.LoadPolicyResolverAsync(cancellationToken);
        authorization.Update(data, policyResolver, timeProvider.GetLocalNow());

        // If another request saves in between, the rowversion check makes this save fail.
        await db.SaveChangesAsync(cancellationToken);

        return await reader.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("la autorización", request.Id);
    }
}
