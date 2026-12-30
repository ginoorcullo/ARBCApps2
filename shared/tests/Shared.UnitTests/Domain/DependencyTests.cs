using System.Reflection;
using Shared.Domain;

namespace Shared.UnitTests.Domain;

/// <summary>Every Domain project gets whatever Shared.Domain depends on, so it may only use the .NET runtime.</summary>
public class DependencyTests
{
    [Test]
    public void SharedDomain_ReferencesOnlyTheRuntime()
    {
        IEnumerable<string?> others = typeof(Result).Assembly.GetReferencedAssemblies()
            .Select(assembly => assembly.Name)
            .Where(name => name?.StartsWith("System.", StringComparison.Ordinal) != true);

        Assert.That(others, Is.Empty);
    }

    [Test]
    public void SharedLibraries_ReferenceNoApp()
    {
        Assembly[] shared =
        [
            typeof(Result).Assembly,
            typeof(Shared.Application.IAuditUser).Assembly,
            typeof(Shared.Infrastructure.AuditInterceptor).Assembly,
            typeof(Shared.Api.ResultExtensions).Assembly,
        ];

        // Apps are the only projects in the repo whose assemblies end in a layer name without starting with "Shared.".
        string[] layers = [".Domain", ".Application", ".Infrastructure", ".Api"];
        IEnumerable<string?> apps = shared
            .SelectMany(assembly => assembly.GetReferencedAssemblies())
            .Select(assembly => assembly.Name)
            .Where(name => name?.StartsWith("Shared.", StringComparison.Ordinal) != true
                && layers.Any(layer => name?.EndsWith(layer, StringComparison.Ordinal) == true));

        Assert.That(apps, Is.Empty);
    }
}
