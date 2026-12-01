using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.Domain.Sessions.Exceptions;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

/// <summary>Validaciones de entrada y caminos de error que complementan las clases de la SPEC §8.1.</summary>
public class DomainInvariantsTests
{
    private static readonly DateTimeOffset Now = RecipeBuilder.CreatedAtUtc;

    private static CookingStepDefinition Step(string code, decimal? temperature = null, string? instructions = null,
        KitchenStation station = KitchenStation.Hot) =>
        new(code, $"Paso {code}", station, 60, 60, temperature, instructions);

    [Theory]
    [InlineData("", 2, "Name")]
    [InlineData("ab", 2, "Name")]
    [InlineData("Receta válida", 0, "Servings")]
    [InlineData("Receta válida", 51, "Servings")]
    public void Create_InvalidDetails_ThrowsDomainValidationWithField(string name, int servings, string field)
    {
        var act = () => Recipe.Create(RecipeBuilder.OwnerId, name, null, servings, Now);

        act.Should().Throw<DomainValidationException>()
            .Which.Extensions["field"].Should().Be(field);
    }

    [Fact]
    public void Create_EmptyOwnerOrNonUtcClock_ThrowsDomainValidation()
    {
        var withoutOwner = () => Recipe.Create(Guid.Empty, "Receta", null, 2, Now);
        var nonUtc = () => Recipe.Create(RecipeBuilder.OwnerId, "Receta", null, 2, Now.ToOffset(TimeSpan.FromHours(-3)));
        var longDescription = () => Recipe.Create(RecipeBuilder.OwnerId, "Receta", new string('x', 1001), 2, Now);

        withoutOwner.Should().Throw<DomainValidationException>().Which.Field.Should().Be("OwnerId");
        nonUtc.Should().Throw<DomainValidationException>().Which.Field.Should().Be("nowUtc");
        longDescription.Should().Throw<DomainValidationException>().Which.Field.Should().Be("Description");
    }

    [Fact]
    public void UpdateDetails_TrimsAndBlankDescriptionBecomesNull()
    {
        var recipe = new RecipeBuilder().Build();

        recipe.UpdateDetails("  Lomo al malbec  ", "   ", 4, Now.AddHours(1));

        recipe.Name.Should().Be("Lomo al malbec");
        recipe.Description.Should().BeNull();
        recipe.Servings.Should().Be(4);
        recipe.UpdatedAtUtc.Should().Be(Now.AddHours(1));
        recipe.CreatedAtUtc.Should().Be(Now);
    }

    [Theory]
    [InlineData("_S1")]
    [InlineData("S 1")]
    [InlineData("CODIGO_DEMASIADO_LARGO")]
    public void AddStep_InvalidCode_ThrowsDomainValidation(string code)
    {
        var recipe = new RecipeBuilder().Build();

        var act = () => recipe.AddStep(Step(code), Now);

        act.Should().Throw<DomainValidationException>().Which.Field.Should().Be("Code");
    }

    [Fact]
    public void AddStep_InvalidFields_ThrowDomainValidation()
    {
        var recipe = new RecipeBuilder().Build();

        recipe.Invoking(r => r.AddStep(Step("A", temperature: 400.1m), Now))
            .Should().Throw<DomainValidationException>().Which.Field.Should().Be("TargetTemperatureCelsius");
        recipe.Invoking(r => r.AddStep(Step("A", temperature: 180.25m), Now))
            .Should().Throw<DomainValidationException>().Which.Field.Should().Be("TargetTemperatureCelsius");
        recipe.Invoking(r => r.AddStep(Step("A", station: (KitchenStation)99), Now))
            .Should().Throw<DomainValidationException>().Which.Field.Should().Be("Station");
        recipe.Invoking(r => r.AddStep(Step("A", instructions: new string('x', 2001)), Now))
            .Should().Throw<DomainValidationException>().Which.Field.Should().Be("Instructions");
        recipe.Steps.Should().BeEmpty();

        var valid = recipe.AddStep(Step("A", temperature: -18.5m, instructions: "  Reservar en frío  "), Now);
        valid.TargetTemperatureCelsius.Should().Be(-18.5m);
        valid.Instructions.Should().Be("Reservar en frío");
    }

    [Fact]
    public void UpdateStep_ChangesFieldsAndKeepsCodeUnique()
    {
        var recipe = new RecipeBuilder().WithStep("A", 60).WithStep("B", 60).Build();
        var a = RecipeBuilder.StepIdOf(recipe, "A");

        var updated = recipe.UpdateStep(a, Step("a2", temperature: 65m), Now.AddMinutes(1));
        var sameCode = recipe.UpdateStep(a, Step("A2"), Now.AddMinutes(2));
        var duplicate = () => recipe.UpdateStep(a, Step("b"), Now);
        var unknown = () => recipe.UpdateStep(Guid.NewGuid(), Step("C"), Now);

        updated.Code.Should().Be("A2");
        sameCode.TargetTemperatureCelsius.Should().BeNull();
        recipe.UpdatedAtUtc.Should().Be(Now.AddMinutes(2));
        duplicate.Should().Throw<DuplicateStepCodeException>().Which.StepCode.Should().Be("B");
        unknown.Should().Throw<UnknownStepReferenceException>();
    }

    [Fact]
    public void RemoveDependency_ExistingAndUnknown()
    {
        var recipe = new RecipeBuilder().WithStep("A", 60).WithStep("B", 60, 600, "A").Build();
        var dependencyId = recipe.Dependencies.Single().Id;

        recipe.RemoveDependency(dependencyId, Now.AddMinutes(1));
        var again = () => recipe.RemoveDependency(dependencyId, Now);

        recipe.Dependencies.Should().BeEmpty();
        again.Should().Throw<UnknownStepReferenceException>().Which.StepId.Should().Be(dependencyId);
    }

    [Fact]
    public void AddDependency_Exceeds500_ThrowsRecipeLimitExceeded()
    {
        var recipe = new RecipeBuilder().Build();
        var ids = Enumerable.Range(0, 33).Select(i => recipe.AddStep(Step($"N{i:D2}"), Now).Id).ToList();
        var added = 0;
        for (var i = 0; i < ids.Count && added < DomainLimits.MaxDependenciesPerRecipe; i++)
        {
            for (var j = i + 1; j < ids.Count && added < DomainLimits.MaxDependenciesPerRecipe; j++, added++)
            {
                recipe.AddDependency(ids[i], ids[j], Now);
            }
        }

        var act = () => recipe.AddDependency(ids[31], ids[32], Now);

        recipe.Dependencies.Should().HaveCount(500);
        act.Should().Throw<RecipeLimitExceededException>()
            .Which.Limit.Should().Be(nameof(DomainLimits.MaxDependenciesPerRecipe));
    }

    [Fact]
    public void Exceptions_ExposeCatalogCodesAndExtensions()
    {
        var predecessor = Guid.NewGuid();
        var successor = Guid.NewGuid();

        var duplicate = new DuplicateDependencyException(predecessor, successor);
        var cycle = new DependencyCycleException(["A", "B", "A"]);
        var stepState = new InvalidStepStateException("S1", ScheduledStepStatus.Done, "StartStep");

        duplicate.Code.Should().Be("duplicate-dependency");
        duplicate.Extensions.Should().Equal(new Dictionary<string, object?>
        {
            ["predecessorStepId"] = predecessor,
            ["successorStepId"] = successor,
        });
        cycle.Code.Should().Be("dependency-cycle");
        cycle.Extensions["cycle"].Should().BeSameAs(cycle.Cycle);
        stepState.Code.Should().Be("invalid-step-state");
        stepState.Extensions["currentStatus"].Should().Be("Done");
        stepState.CurrentStatus.Should().Be(ScheduledStepStatus.Done);
        stepState.AttemptedAction.Should().Be("StartStep");
    }

    [Fact]
    public void KitchenSession_InvalidTargetOrStepState_Throws()
    {
        var recipe = new RecipeBuilder().WithStep("UNICO", 90).Build();
        var stepId = RecipeBuilder.StepIdOf(recipe, "UNICO");
        var now = new DateTimeOffset(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

        var tooFar = () => KitchenSession.Create(recipe, now.AddDays(7).AddSeconds(1), now);
        var nonUtc = () => KitchenSession.Create(recipe, RecipeBuilder.GoldenTargetUtc.ToOffset(TimeSpan.FromHours(-3)), now);
        tooFar.Should().Throw<DomainValidationException>().Which.Field.Should().Be("TargetServeTimeUtc");
        nonUtc.Should().Throw<DomainValidationException>().Which.Field.Should().Be("TargetServeTimeUtc");

        var session = KitchenSession.Create(recipe, RecipeBuilder.GoldenTargetUtc, now);
        session.Invoking(s => s.StartStep(stepId, now)).Should().Throw<InvalidSessionStateException>();
        session.Start(now);
        session.Invoking(s => s.CompleteStep(stepId, now)).Should().Throw<InvalidStepStateException>()
            .Which.Extensions["attemptedAction"].Should().Be("CompleteStep");
        session.Invoking(s => s.StartStep(Guid.NewGuid(), now)).Should().Throw<UnknownStepReferenceException>();

        var started = session.StartStep(stepId, now);
        started.Step.DueNotifiedAtUtc.Should().Be(now);
        session.Invoking(s => s.StartStep(stepId, now)).Should().Throw<InvalidStepStateException>()
            .Which.StepCode.Should().Be("UNICO");
    }
}
