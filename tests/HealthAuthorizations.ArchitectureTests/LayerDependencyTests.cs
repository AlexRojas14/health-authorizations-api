using System.Reflection;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Infrastructure.Persistence;
using NetArchTest.Rules;

namespace HealthAuthorizations.ArchitectureTests;

/// <summary>Enforces the Clean Architecture dependency rule: dependencies only point inwards.</summary>
public class LayerDependencyTests
{
    private const string DomainNamespace = "HealthAuthorizations.Domain";
    private const string ApplicationNamespace = "HealthAuthorizations.Application";
    private const string InfrastructureNamespace = "HealthAuthorizations.Infrastructure";
    private const string ApiNamespace = "HealthAuthorizations.Api";

    private static readonly Assembly DomainAssembly = typeof(Authorization).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IApplicationDbContext).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(ApplicationDbContext).Assembly;

    [Fact]
    public void Domain_DoesNotDependOnOtherLayersOrFrameworks()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                ApplicationNamespace,
                InfrastructureNamespace,
                ApiNamespace,
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Application_DoesNotDependOnInfrastructureOrApi()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, ApiNamespace, "Microsoft.EntityFrameworkCore.SqlServer", "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnApi()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNamespace)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void DomainEntities_DoNotExposePublicSetters()
    {
        var result = Types.InAssembly(DomainAssembly)
            .That()
            .ResideInNamespace(DomainNamespace)
            .And()
            .AreClasses()
            .Should()
            .MeetCustomRule(new NoPublicSettersRule())
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void InfrastructureImplementations_AreNotPublic()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .That()
            .ResideInNamespaceStartingWith($"{InfrastructureNamespace}.Persistence")
            .And()
            .DoNotHaveName(nameof(ApplicationDbContext))
            .And()
            .DoNotResideInNamespace($"{InfrastructureNamespace}.Persistence.Migrations")
            .Should()
            .NotBePublic()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Fact]
    public void MessagingImplementations_AreNotPublic()
    {
        // Only the options bound from configuration are public.
        var result = Types.InAssembly(InfrastructureAssembly)
            .That()
            .ResideInNamespaceStartingWith($"{InfrastructureNamespace}.Messaging")
            .And()
            .DoNotHaveNameEndingWith("Options")
            .Should()
            .NotBePublic()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Tipos que violan la regla: " + string.Join(", ", result.FailingTypeNames ?? []);

    /// <summary>State must change only through domain methods, never through public setters.</summary>
    private sealed class NoPublicSettersRule : ICustomRule
    {
        public bool MeetsRule(Mono.Cecil.TypeDefinition type) =>
            type.Properties.All(p => p.SetMethod is null || !p.SetMethod.IsPublic || IsInitOnly(p.SetMethod));

        private static bool IsInitOnly(Mono.Cecil.MethodDefinition setter) =>
            setter.ReturnType is Mono.Cecil.RequiredModifierType modifier
            && modifier.ModifierType.FullName == "System.Runtime.CompilerServices.IsExternalInit";
    }
}
