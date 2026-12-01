using System.Reflection;
using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Presentation.ErrorHandling;
using Xunit;

namespace MiseEnPlace.UnitTests.Architecture;

/// <summary>Cada excepción de dominio tiene que llegar al cliente con su status y su título (ADR-002).</summary>
public class ProblemDetailsMappingTests
{
    private static readonly IReadOnlyList<Type> ConcreteDomainExceptions = typeof(DomainException).Assembly
        .GetTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsSubclassOf(typeof(DomainException)))
        .ToList();

    [Fact]
    public void EveryDomainException_HasExplicitProblemMapping()
    {
        ConcreteDomainExceptions.Should().NotBeEmpty();

        var unmapped = ConcreteDomainExceptions.Where(t => !ExceptionProblemMap.Mappings.ContainsKey(t)).ToList();
        unmapped.Should().BeEmpty("toda subclase concreta de DomainException necesita su fila en ExceptionProblemMap");

        foreach (var type in ConcreteDomainExceptions)
        {
            var exception = CreateWithDefaultArguments(type);
            ExceptionProblemMap.Mappings[type].Code.Should().Be(exception.Code,
                $"el mapeo de {type.Name} tiene que usar el mismo código que la excepción");
            ExceptionProblemMap.Mappings[type].Status.Should().BeOneOf(409, 422);
        }
    }

    [Fact]
    public void EveryProblemCode_HasSpanishTitle()
    {
        var codes = ExceptionProblemMap.Mappings.Values.Select(m => m.Code)
            .Concat(ProblemTypes.CodesByStatus.Values)
            .Distinct(StringComparer.Ordinal);

        foreach (var code in codes)
        {
            ProblemTypes.Titles.Should().ContainKey(code);
            ProblemTypes.Titles[code].Should().NotBeNullOrWhiteSpace().And.EndWith(".");
        }
    }

    private static DomainException CreateWithDefaultArguments(Type type)
    {
        var constructor = type.GetConstructors().OrderBy(c => c.GetParameters().Length).First();
        var arguments = constructor.GetParameters().Select(p => DefaultArgument(p.ParameterType)).ToArray();
        return (DomainException)constructor.Invoke(arguments);
    }

    private static object? DefaultArgument(Type type)
    {
        if (type == typeof(string))
        {
            return "X";
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            return Array.CreateInstance(type.GetGenericArguments()[0], 0);
        }

        return type.IsValueType ? Activator.CreateInstance(type) : null;
    }
}
