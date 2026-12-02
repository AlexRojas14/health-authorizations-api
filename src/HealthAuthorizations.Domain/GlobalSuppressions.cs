using System.Diagnostics.CodeAnalysis;

// EF Core materializes entities through parameterless constructors and private
// setters via reflection. Keeping them private protects the domain invariants;
// the analyzer cannot see that usage and reports them as dead code.
[assembly: SuppressMessage(
    "Major Code Smell",
    "S1144:Unused private types or members should be removed",
    Justification = "Private constructors and setters required by EF Core.",
    Scope = "namespaceanddescendants",
    Target = "~N:HealthAuthorizations.Domain")]
