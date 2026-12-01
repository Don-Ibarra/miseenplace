using System.Net;
using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.IntegrationTests.Infrastructure;
using MiseEnPlace.Presentation.Contracts;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class StepsAndDependenciesEndpointsTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task PostStep_DuplicateCode_Returns409ProblemDetails()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateRecipeAsync();
        await chef.AddStepAsync(recipe.Id, "S1", 600, 300);

        // El código se normaliza a mayúsculas: "s1" choca con "S1".
        using var response = await chef.PostAsync($"/api/v1/recipes/{recipe.Id}/steps",
            new CookingStepRequest("s1", "Otro paso", KitchenStation.Cold, 60, 0, null, null));

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "duplicate-step-code");
    }

    [Fact]
    public async Task PostDependency_Cycle_Returns422WithCycleExtension()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateRecipeAsync("Ciclo", new StepSpec[]
        {
            new("A", "Paso A", KitchenStation.Hot, 60, 60),
            new("B", "Paso B", KitchenStation.Hot, 60, 60, "A"),
            new("C", "Paso C", KitchenStation.Hot, 60, 60, "B"),
        });

        using var response = await chef.PostAsync($"/api/v1/recipes/{recipe.Id}/dependencies",
            new StepDependencyRequest(recipe.Step("C"), recipe.Step("A")));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "dependency-cycle");
        problem.GetProperty("cycle").EnumerateArray().Select(e => e.GetString())
            .Should().Equal("A", "B", "C", "A");
    }

    [Fact]
    public async Task DeleteStep_ReferencedByBlueprint_Returns409()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateRecipeAsync();
        var step = await chef.AddStepAsync(recipe.Id, "S1", 600, 300);
        await chef.PutBlueprintAsync(recipe.Id, new PlatingBlueprintRequest(PlateShape.Round, 280, null,
        [
            new PlatingElementRequest(step.Id, "Salsa", 0m, 0m, 0, 30m, 40m, ElementShape.Swoosh, 0,
                PlatingTool.Spoon),
        ]));

        using var response = await chef.DeleteAsync($"/api/v1/recipes/{recipe.Id}/steps/{step.Id}");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "step-referenced-by-plating");
    }
}
