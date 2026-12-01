using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Scheduling;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

public class DagValidatorTests
{
    [Fact]
    public void EnsureAcyclic_Dag_ReturnsDeterministicTopologicalOrder()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var reversed = new RecipeBuilder()
            .WithStep("S7", 120, 60)
            .WithStep("S6", 300, 120)
            .WithStep("S5", 480, 60)
            .WithStep("S4", 240, 120)
            .WithStep("S3", 300, 300)
            .WithStep("S2", 1200, 600)
            .WithStep("S1", 1800, 900)
            .Build();
        foreach (var (pred, succ) in new[] { ("S6", "S7"), ("S3", "S7"), ("S1", "S7"), ("S5", "S6"), ("S4", "S5"), ("S2", "S3") })
        {
            reversed.AddDependency(RecipeBuilder.StepIdOf(reversed, pred), RecipeBuilder.StepIdOf(reversed, succ),
                RecipeBuilder.CreatedAtUtc);
        }

        var order = DagValidator.EnsureAcyclic(recipe.Steps, recipe.Dependencies);
        var orderFromReversedInput = DagValidator.EnsureAcyclic(reversed.Steps, reversed.Dependencies);

        order.Select(s => s.Code).Should().Equal("S1", "S2", "S3", "S4", "S5", "S6", "S7");
        orderFromReversedInput.Select(s => s.Code).Should().Equal("S1", "S2", "S3", "S4", "S5", "S6", "S7");
    }

    [Fact]
    public void EnsureAcyclic_CycleLoadedFromStorage_ThrowsWithCanonicalCycle()
    {
        // El agregado nunca deja crear un ciclo: se simulan datos corruptos tal como vendrían de la base.
        var recipeId = Guid.NewGuid();
        string[] codes = ["W", "X", "Y", "Z"];
        var steps = codes
            .Select(code => new CookingStep(recipeId,
                new CookingStepDefinition(code, $"Paso {code}", KitchenStation.Hot, 60, 60, null, null)))
            .ToDictionary(s => s.Code);
        var dependencies = new[] { ("W", "X"), ("X", "Y"), ("Y", "Z"), ("Z", "X") }
            .Select(e => new StepDependency(recipeId, steps[e.Item1].Id, steps[e.Item2].Id))
            .ToList();

        var act = () => DagValidator.EnsureAcyclic(steps.Values.ToList(), dependencies);

        act.Should().Throw<DependencyCycleException>()
            .Which.Cycle.Should().Equal("X", "Y", "Z", "X");
    }

    [Fact]
    public void Canonicalize_RotatesToSmallestCode()
    {
        DagValidator.Canonicalize(["Z", "X", "Y", "Z"]).Should().Equal("X", "Y", "Z", "X");
        DagValidator.Canonicalize(["B", "A", "B"]).Should().Equal("A", "B", "A");
    }
}
