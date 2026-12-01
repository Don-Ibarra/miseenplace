using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using MiseEnPlace.Application.Common.Paging;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.IntegrationTests.Infrastructure;
using MiseEnPlace.Presentation.Contracts;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class RecipesEndpointsTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task Post_ValidRecipe_Returns201WithLocation()
    {
        var chef = await ChefAsync();

        using var response = await chef.PostAsync("/api/v1/recipes",
            new RecipeRequest("Risotto de hongos", "Para el menú de invierno.", 4));

        var recipe = await AuthenticatedClient.ReadAsync<RecipeDetailDto>(response, HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.AbsolutePath.Should().EndWithEquivalentOf($"/api/v1/recipes/{recipe.Id}");
        recipe.Name.Should().Be("Risotto de hongos");
        recipe.Servings.Should().Be(4);
        recipe.Steps.Should().BeEmpty();
        recipe.HasBlueprint.Should().BeFalse();

        var fetched = await chef.GetOkAsync<RecipeDetailDto>(response.Headers.Location.AbsolutePath);
        fetched.Id.Should().Be(recipe.Id);
    }

    [Fact]
    public async Task Post_UnknownJsonProperty_Returns400()
    {
        var chef = await ChefAsync();
        // Mass assignment (OWASP API3): el dueño sale del token, nunca del body.
        using var content = new StringContent(
            $$"""{"name":"Receta","servings":2,"ownerId":"{{Guid.NewGuid()}}"}""", Encoding.UTF8, "application/json");

        using var response = await chef.Http.PostAsync(new Uri("/api/v1/recipes", UriKind.Relative), content);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation-failed");
    }

    [Fact]
    public async Task Post_InvalidServings_Returns400WithCamelCaseErrors()
    {
        var chef = await ChefAsync();

        using var response = await chef.PostAsync("/api/v1/recipes", new RecipeRequest("Receta", null, 0));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation-failed");
        problem.ErrorKeys().Should().Contain("servings").And.NotContain("Servings");
    }

    [Fact]
    public async Task Get_List_IsPaginatedAndOwnerScoped()
    {
        var chef = await ChefAsync();
        var otherChef = await ChefAsync();
        foreach (var name in new[] { "Receta uno", "Receta dos", "Receta tres" })
        {
            await chef.CreateRecipeAsync(name);
        }

        await otherChef.CreateRecipeAsync("Receta ajena");

        var firstPage = await chef.GetOkAsync<PagedResult<RecipeSummaryDto>>("/api/v1/recipes?page=1&pageSize=2");
        var secondPage = await chef.GetOkAsync<PagedResult<RecipeSummaryDto>>("/api/v1/recipes?page=2&pageSize=2");

        firstPage.TotalCount.Should().Be(3);
        firstPage.Page.Should().Be(1);
        firstPage.PageSize.Should().Be(2);
        firstPage.Items.Should().HaveCount(2);
        secondPage.Items.Should().ContainSingle();
        firstPage.Items.Concat(secondPage.Items).Select(r => r.Name)
            .Should().BeEquivalentTo("Receta uno", "Receta dos", "Receta tres");

        var others = await otherChef.GetOkAsync<PagedResult<RecipeSummaryDto>>("/api/v1/recipes");
        others.TotalCount.Should().Be(1);
        others.Items.Should().ContainSingle().Which.Name.Should().Be("Receta ajena");
    }

    [Fact]
    public async Task Delete_WithActiveSession_Returns409()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateGoldenCaseAAsync();
        var session = await chef.CreateSessionAsync(recipe.Id, GoldenCases.ServeInOneHour());

        using var response = await chef.DeleteAsync($"/api/v1/recipes/{recipe.Id}");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "recipe-has-active-sessions");
        problem.GetProperty("activeSessionIds").EnumerateArray().Select(e => e.GetGuid())
            .Should().Equal(session.Id);
        (await chef.GetOkAsync<RecipeDetailDto>($"/api/v1/recipes/{recipe.Id}")).Id.Should().Be(recipe.Id);
    }
}
