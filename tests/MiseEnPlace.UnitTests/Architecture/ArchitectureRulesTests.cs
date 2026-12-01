using System.Reflection;
using FluentAssertions;
using MiseEnPlace.Application;
using MiseEnPlace.Domain.Recipes;
using Xunit;

namespace MiseEnPlace.UnitTests.Architecture;

/// <summary>Reglas de dependencia de ADR-001 verificadas sobre los ensamblados compilados.</summary>
public class ArchitectureRulesTests
{
    private static readonly Assembly DomainAssembly = typeof(Recipe).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(DependencyInjection).Assembly;

    private static List<string> ReferencedAssembliesStartingWith(Assembly assembly, params string[] prefixes) =>
        assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .Where(name => prefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
            .ToList();

    [Fact]
    public void Domain_DoesNotReferenceFrameworks()
    {
        ReferencedAssembliesStartingWith(DomainAssembly,
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Microsoft.Extensions", "MediatR",
                "FluentValidation", "Npgsql", "MiseEnPlace.Application", "MiseEnPlace.Infrastructure",
                "MiseEnPlace.Presentation")
            .Should().BeEmpty();
    }

    [Fact]
    public void Application_DoesNotReferenceEfCoreOrSignalR()
    {
        ReferencedAssembliesStartingWith(ApplicationAssembly,
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "MiseEnPlace.Infrastructure",
                "MiseEnPlace.Presentation")
            .Should().BeEmpty();
    }

    [Fact]
    public void Infrastructure_DoesNotReferencePresentation()
    {
        var infrastructure = Assembly.Load("MiseEnPlace.Infrastructure");

        ReferencedAssembliesStartingWith(infrastructure, "MiseEnPlace.Presentation").Should().BeEmpty();
    }
}
