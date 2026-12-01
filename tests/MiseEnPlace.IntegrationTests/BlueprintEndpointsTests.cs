using System.Net;
using FluentAssertions;
using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.IntegrationTests.Infrastructure;
using MiseEnPlace.Presentation.Contracts;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class BlueprintEndpointsTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    /// <summary>El plano que siembra <c>DemoDataSeeder</c> para el caso dorado A.</summary>
    private static PlatingBlueprintRequest GoldenBlueprint(TestRecipe recipe) =>
        new(PlateShape.Round, 280, "Servir caliente.",
        [
            new(recipe.Step("S1"), "Demi-glace", 0.0m, -40.0m, 0, 30.0m, 90.0m, ElementShape.Swoosh, 20,
                PlatingTool.Spoon),
            new(recipe.Step("S3"), "Puré de papa", -35.0m, 10.0m, 1, 120.0m, 60.0m, ElementShape.Quenelle, 45,
                PlatingTool.Spoon),
            new(recipe.Step("S6"), "Lomo en medallones", 25.0m, 5.0m, 2, 180.0m, 70.0m, ElementShape.Circle, 0,
                PlatingTool.Tweezers),
            new(recipe.Step("S7"), "Brotes", 30.0m, 15.0m, 3, 2.0m, 15.0m, ElementShape.Dot, 0,
                PlatingTool.Tweezers),
        ]);

    [Fact]
    public async Task Put_ValidBlueprint_RoundTripsThroughGet()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateGoldenCaseAAsync();
        var request = GoldenBlueprint(recipe);

        var saved = await chef.PutBlueprintAsync(recipe.Id, request);
        var fetched = await chef.GetOkAsync<PlatingBlueprintDto>($"/api/v1/recipes/{recipe.Id}/blueprint");

        fetched.Id.Should().Be(saved.Id);
        fetched.RecipeId.Should().Be(recipe.Id);
        fetched.PlateShape.Should().Be(PlateShape.Round);
        fetched.PlateDiameterMm.Should().Be(280);
        fetched.Notes.Should().Be("Servir caliente.");
        fetched.CoordinateSystem.Should().NotBeNullOrWhiteSpace();
        fetched.Elements.Select(e => new PlatingElementRequest(e.SourceStepId, e.Label, e.XMm, e.YMm, e.Layer,
                e.WeightGrams, e.FootprintMm, e.Shape, e.RotationDegrees, e.Tool))
            .Should().Equal(request.Elements);
        fetched.Elements.Select(e => e.SourceStepCode).Should().Equal("S1", "S3", "S6", "S7");
        (await chef.GetOkAsync<RecipeDetailDto>($"/api/v1/recipes/{recipe.Id}")).HasBlueprint.Should().BeTrue();
    }

    [Fact]
    public async Task Put_ElementOutsidePlate_Returns422()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateRecipeAsync();
        var step = await chef.AddStepAsync(recipe.Id, "S1", 600, 300);

        // Centro a 130 mm con 40 mm de huella: el borde llega a 150 mm en un plato de 140 mm de radio.
        using var response = await chef.PutAsync($"/api/v1/recipes/{recipe.Id}/blueprint",
            new PlatingBlueprintRequest(PlateShape.Round, 280, null,
            [
                new PlatingElementRequest(step.Id, "Salsa", 130m, 0m, 0, 30m, 40m, ElementShape.Dot, 0,
                    PlatingTool.SqueezeBottle),
            ]));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity,
            "element-outside-plate");
        problem.GetProperty("label").GetString().Should().Be("Salsa");
        problem.GetProperty("plateDiameterMm").GetInt32().Should().Be(280);
    }

    [Fact]
    public async Task Get_NoBlueprint_Returns404()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateRecipeAsync();

        using var response = await chef.GetAsync($"/api/v1/recipes/{recipe.Id}/blueprint");

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "resource-not-found");
    }
}
