using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

public class PlatingBlueprintTests
{
    private static readonly DateTimeOffset Now = RecipeBuilder.CreatedAtUtc;

    private static (Recipe Recipe, Guid StepId) RecipeWithOneStep()
    {
        var recipe = new RecipeBuilder().WithStep("PURE", 300).Build();
        return (recipe, RecipeBuilder.StepIdOf(recipe, "PURE"));
    }

    private static PlatingElementDefinition Element(Guid stepId, string label, decimal x, decimal y,
        decimal footprint, int layer = 0) =>
        new(stepId, label, x, y, layer, 50m, footprint, ElementShape.Dot, 0, PlatingTool.Spoon);

    [Fact]
    public void Upsert_RoundPlate_ElementTouchingRim_IsValid()
    {
        var (recipe, stepId) = RecipeWithOneStep();

        // (54, 72) está a 90 mm del centro: 90 + 10 == 100 = R, el borde cuenta como adentro.
        var blueprint = recipe.UpsertBlueprint(PlateShape.Round, 200, "Puntos al borde",
            [Element(stepId, "Eje", 0m, 90m, 20m), Element(stepId, "Diagonal", 54m, 72m, 20m)], Now);

        blueprint.Elements.Should().HaveCount(2);
        blueprint.RecipeId.Should().Be(recipe.Id);
        blueprint.PlateDiameterMm.Should().Be(200);
        recipe.Blueprint.Should().BeSameAs(blueprint);
    }

    [Fact]
    public void Upsert_RoundPlate_ElementOutside_ThrowsElementOutsidePlate()
    {
        var (recipe, stepId) = RecipeWithOneStep();

        var act = () => recipe.UpsertBlueprint(PlateShape.Round, 200, null,
            [Element(stepId, "Fuera", 60m, 80m, 2m)], Now);

        var exception = act.Should().Throw<ElementOutsidePlateException>().Which;
        exception.Extensions["label"].Should().Be("Fuera");
        exception.Extensions["xMm"].Should().Be(60m);
        exception.Extensions["yMm"].Should().Be(80m);
        exception.Extensions["footprintMm"].Should().Be(2m);
        exception.Extensions["plateDiameterMm"].Should().Be(200);
        recipe.Blueprint.Should().BeNull();
    }

    [Fact]
    public void Upsert_SquarePlate_CornerElement_UsesAxisBounds()
    {
        var (recipe, stepId) = RecipeWithOneStep();
        var corner = Element(stepId, "Esquina", 90m, -90m, 20m);

        var onSquare = recipe.UpsertBlueprint(PlateShape.Square, 200, null, [corner], Now);
        var onRound = () => recipe.UpsertBlueprint(PlateShape.Round, 200, null, [corner], Now);
        var pastTheEdge = () => recipe.UpsertBlueprint(PlateShape.Square, 200, null,
            [Element(stepId, "Afuera", 90.1m, 0m, 20m)], Now);

        onSquare.Elements.Should().ContainSingle().Which.Position.Should().Be(new PlatePosition(90m, -90m));
        onRound.Should().Throw<ElementOutsidePlateException>();
        pastTheEdge.Should().Throw<ElementOutsidePlateException>();
    }

    [Fact]
    public void Upsert_ForeignSourceStep_ThrowsUnknownStepReference()
    {
        var (recipe, _) = RecipeWithOneStep();
        var foreign = Guid.NewGuid();

        var act = () => recipe.UpsertBlueprint(PlateShape.Round, 280, null,
            [Element(foreign, "Ajeno", 0m, 0m, 20m)], Now);

        act.Should().Throw<UnknownStepReferenceException>()
            .Which.Extensions["stepId"].Should().Be(foreign);
    }

    [Fact]
    public void Upsert_Exceeds100Elements_ThrowsRecipeLimitExceeded()
    {
        var (recipe, stepId) = RecipeWithOneStep();
        var elements = Enumerable.Range(0, DomainLimits.MaxPlatingElements + 1)
            .Select(i => Element(stepId, $"Punto {i}", 0m, 0m, 10m))
            .ToList();

        var act = () => recipe.UpsertBlueprint(PlateShape.Round, 280, null, elements, Now);

        act.Should().Throw<RecipeLimitExceededException>()
            .Which.Extensions["limit"].Should().Be(nameof(DomainLimits.MaxPlatingElements));
    }

    [Fact]
    public void Upsert_ReplacesPreviousElements()
    {
        var (recipe, stepId) = RecipeWithOneStep();
        recipe.UpsertBlueprint(PlateShape.Round, 280, null,
            [Element(stepId, "Viejo A", 0m, 0m, 20m), Element(stepId, "Viejo B", 10m, 10m, 20m)], Now);

        var blueprint = recipe.UpsertBlueprint(PlateShape.Square, 300, "Nueva versión",
            [Element(stepId, "Arriba", 0m, 0m, 20m, layer: 2), Element(stepId, "Base", 0m, 0m, 60m, layer: 0),
             Element(stepId, "Salsa", 30m, 0m, 20m, layer: 0)],
            Now.AddMinutes(5));

        blueprint.PlateShape.Should().Be(PlateShape.Square);
        blueprint.Notes.Should().Be("Nueva versión");
        blueprint.UpdatedAtUtc.Should().Be(Now.AddMinutes(5));
        blueprint.Elements.Select(e => (e.Label, e.Layer, e.SortOrder))
            .Should().Equal(("Base", 0, 1), ("Salsa", 0, 2), ("Arriba", 2, 0));
        blueprint.Elements.Should().OnlyContain(e => e.BlueprintId == blueprint.Id && e.SourceStepId == stepId);
        recipe.Blueprint.Should().BeSameAs(blueprint);
    }
}
