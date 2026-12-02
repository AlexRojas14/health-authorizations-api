using FluentValidation;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Authorizations;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Authorizations.ChangeStatus;

/// <summary>
/// Changes the status of an authorization (deactivation). Records are never
/// deleted: the authorization stays available for history and audit.
/// </summary>
public sealed record ChangeAuthorizationStatusCommand(
    long Id,
    string ExpectedVersion,
    AuthorizationStatus Status,
    string? Reason) : IRequest<AuthorizationDetailDto>;

internal sealed class ChangeAuthorizationStatusValidator : AbstractValidator<ChangeAuthorizationStatusCommand>
{
    public ChangeAuthorizationStatusValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ExpectedVersion).MustBeAVersion();
        RuleFor(x => x.Status).IsInEnum().WithName("estado");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500).WithName("motivo");
    }
}

internal sealed class ChangeAuthorizationStatusHandler(
    IApplicationDbContext db,
    AuthorizationReader reader,
    TimeProvider timeProvider) : IRequestHandler<ChangeAuthorizationStatusCommand, AuthorizationDetailDto>
{
    public async Task<AuthorizationDetailDto> Handle(
        ChangeAuthorizationStatusCommand request,
        CancellationToken cancellationToken)
    {
        var authorization = await db.Authorizations.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("la autorización", request.Id);

        db.EnsureVersion(authorization, request.ExpectedVersion);

        authorization.ChangeStatus(request.Status, request.Reason, timeProvider.GetLocalNow());
        await db.SaveChangesAsync(cancellationToken);

        return await reader.FindAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("la autorización", request.Id);
    }
}
