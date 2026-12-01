using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

public class RecipeGraphTests
{
    private static readonly DateTimeOffset Now = RecipeBuilder.CreatedAtUtc;

    private static CookingStepDefinition Step(string code, int durationSeconds = 60) =>
        new(code, $"Paso {code}", KitchenStation.Hot, durationSeconds, 60, null, null);

    [Fact]
    public void AddStep_DuplicateCode_ThrowsDuplicateStepCode()
    {
        var recipe = new RecipeBuilder().WithStep("S1", 60).Build();

        var act = () => recipe.AddStep(Step("s1"), Now);

        act.Should().Throw<DuplicateStepCodeException>()
            .Which.Extensions.Should().ContainKey("code").WhoseValue.Should().Be("S1");
        recipe.Steps.Should().HaveCount(1);
    }

    [Fact]
    public void AddStep_LowercaseCode_IsNormalizedToUpper()
    {
        var recipe = new RecipeBuilder().Build();

        var step = recipe.AddStep(Step("mise_1"), Now);

        step.Code.Should().Be("MISE_1");
        step.RecipeId.Should().Be(recipe.Id);
    }

    [Fact]
    public void AddStep_Exceeds200_ThrowsRecipeLimitExceeded()
    {
        var recipe = new RecipeBuilder().Build();
        for (var i = 0; i < DomainLimits.MaxStepsPerRecipe; i++)
        {
            recipe.AddStep(Step($"S{i}"), Now);
        }

        var act = () => recipe.AddStep(Step("EXTRA"), Now);

        var exception = act.Should().Throw<RecipeLimitExceededException>().Which;
        exception.Extensions["limit"].Should().Be(nameof(DomainLimits.MaxStepsPerRecipe));
        exception.Extensions["maxAllowed"].Should().Be(200);
    }

    [Fact]
    public void AddDependency_SelfLoop_ThrowsSelfDependency()
    {
        var recipe = new RecipeBuilder().WithStep("S1", 60).Build();
        var s1 = RecipeBuilder.StepIdOf(recipe, "S1");

        var act = () => recipe.AddDependency(s1, s1, Now);

        act.Should().Throw<SelfDependencyException>()
            .Which.Extensions["stepId"].Should().Be(s1);
    }

    [Fact]
    public void AddDependency_Duplicate_ThrowsDuplicateDependency()
    {
        var recipe = new RecipeBuilder().WithStep("A", 60).WithStep("B", 60, 600, "A").Build();

        var act = () => recipe.AddDependency(
            RecipeBuilder.StepIdOf(recipe, "A"), RecipeBuilder.StepIdOf(recipe, "B"), Now);

        act.Should().Throw<DuplicateDependencyException>();
        recipe.Dependencies.Should().HaveCount(1);
    }

    [Fact]
    public void AddDependency_UnknownStep_ThrowsUnknownStepReference()
    {
        var recipe = new RecipeBuilder().WithStep("A", 60).Build();
        var unknown = Guid.NewGuid();

        var act = () => recipe.AddDependency(RecipeBuilder.StepIdOf(recipe, "A"), unknown, Now);

        act.Should().Throw<UnknownStepReferenceException>()
            .Which.Extensions["stepId"].Should().Be(unknown);
    }

    [Fact]
    public void AddDependency_ClosingCycle_ThrowsWithCanonicalCycle()
    {
        var recipe = new RecipeBuilder()
            .WithStep("X", 60)
            .WithStep("Y", 60, 600, "X")
            .WithStep("Z", 60, 600, "Y")
            .Build();

        var act = () => recipe.AddDependency(
            RecipeBuilder.StepIdOf(recipe, "Z"), RecipeBuilder.StepIdOf(recipe, "X"), Now);

        act.Should().Throw<DependencyCycleException>()
            .Which.Cycle.Should().Equal("X", "Y", "Z", "X");
        recipe.Dependencies.Should().HaveCount(2);
    }

    [Fact]
    public void RemoveStep_RemovesIncidentDependencies()
    {
        var recipe = new RecipeBuilder()
            .WithStep("A", 60)
            .WithStep("B", 60, 600, "A")
            .WithStep("C", 60, 600, "B")
            .WithStep("D", 60, 600, "A")
            .Build();
        var b = RecipeBuilder.StepIdOf(recipe, "B");

        recipe.RemoveStep(b, Now.AddMinutes(1));

        recipe.Steps.Select(s => s.Code).Should().Equal("A", "C", "D");
        recipe.Dependencies.Should().ContainSingle()
            .Which.SuccessorStepId.Should().Be(RecipeBuilder.StepIdOf(recipe, "D"));
        recipe.UpdatedAtUtc.Should().Be(Now.AddMinutes(1));
    }

    [Fact]
    public void RemoveStep_ReferencedByPlating_ThrowsStepReferencedByPlating()
    {
        var recipe = new RecipeBuilder().WithStep("PURE", 60).Build();
        var pure = RecipeBuilder.StepIdOf(recipe, "PURE");
        recipe.UpsertBlueprint(PlateShape.Round, 280, null,
            [new PlatingElementDefinition(pure, "Quenelle de puré", 0m, 0m, 0, 80m, 40m,
                ElementShape.Quenelle, 45, PlatingTool.Spoon)],
            Now);

        var act = () => recipe.RemoveStep(pure, Now);

        var exception = act.Should().Throw<StepReferencedByPlatingElementException>().Which;
        exception.ElementLabels.Should().Equal("Quenelle de puré");
        exception.Extensions["elementLabels"].Should().BeSameAs(exception.ElementLabels);
        recipe.Steps.Should().HaveCount(1);
    }
}
