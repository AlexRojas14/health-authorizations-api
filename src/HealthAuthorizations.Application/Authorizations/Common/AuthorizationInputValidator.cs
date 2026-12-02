using FluentValidation;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Application.Authorizations.Common;

/// <summary>
/// Shape checks for the authorization payload. Rules that need data (existing
/// and active participants, allowed services, cost policy) live in the domain.
/// </summary>
internal abstract class AuthorizationInputValidator<T> : AbstractValidator<T>
    where T : IAuthorizationInput
{
    protected AuthorizationInputValidator()
    {
        RuleFor(x => x.AffiliateId).GreaterThan(0).WithName("afiliado");
        RuleFor(x => x.ProviderId).GreaterThan(0).WithName("prestador");
        RuleFor(x => x.AuthorizationDate).NotEmpty().WithName("fecha de autorización");
        RuleFor(x => x.Diagnosis).MaximumLength(500).WithName("diagnóstico");
        RuleFor(x => x.Notes).MaximumLength(1000).WithName("notas");

        RuleFor(x => x.Services)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("La autorización debe contener al menos un servicio.")
            .Must(s => s.Count <= Authorization.MaxServices)
            .WithMessage($"La autorización admite como máximo {Authorization.MaxServices} servicios.");

        RuleForEach(x => x.Services).ChildRules(service =>
        {
            service.RuleFor(s => s.ServiceTypeId).GreaterThan(0).WithName("tipo de servicio");
            service.RuleFor(s => s.Description).NotEmpty().MaximumLength(300).WithName("descripción");
            service.RuleFor(s => s.ClaimedAmount)
                .GreaterThan(0)
                .LessThanOrEqualTo(Money.MaxValue)
                .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .WithName("monto reclamado");
        });
    }
}

internal static class ConcurrencyValidationExtensions
{
    public static IRuleBuilderOptions<T, string> MustBeAVersion<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Must(token => ConcurrencyToken.TryDecode(token, out _))
            .WithMessage("La versión indicada no es válida.")
            .WithName("versión");
}
