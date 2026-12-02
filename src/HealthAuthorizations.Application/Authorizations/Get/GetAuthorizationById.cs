using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Common.Exceptions;
using MediatR;

namespace HealthAuthorizations.Application.Authorizations.Get;

/// <summary>Full detail of an authorization, active or inactive.</summary>
public sealed record GetAuthorizationByIdQuery(long Id) : IRequest<AuthorizationDetailDto>;

internal sealed class GetAuthorizationByIdHandler(AuthorizationReader reader)
    : IRequestHandler<GetAuthorizationByIdQuery, AuthorizationDetailDto>
{
    public async Task<AuthorizationDetailDto> Handle(GetAuthorizationByIdQuery request, CancellationToken cancellationToken) =>
        await reader.FindAsync(request.Id, cancellationToken)
        ?? throw new NotFoundException("la autorización", request.Id);
}
