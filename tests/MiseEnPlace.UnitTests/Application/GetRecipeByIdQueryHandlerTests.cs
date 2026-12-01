using FluentAssertions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Queries.GetRecipeById;
using MiseEnPlace.UnitTests.Builders;
using MiseEnPlace.UnitTests.Fakes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class GetRecipeByIdQueryHandlerTests
{
    [Fact]
    public async Task Handle_OtherOwnersRecipe_ThrowsNotFound()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var otherChef = new FixedCurrentUser(Guid.Parse("0193a1b2-0000-7000-8000-000000000099"));
        var handler = new GetRecipeByIdQueryHandler(new InMemoryRecipeRepository(recipe), otherChef);

        var act = () => handler.Handle(new GetRecipeByIdQuery(recipe.Id), CancellationToken.None);

        (await act.Should().ThrowAsync<NotFoundException>()).Which.ResourceName.Should().Be("Recipe");
    }

    [Fact]
    public async Task Handle_OwnRecipe_ReturnsDetailWithDependencyCodes()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var handler = new GetRecipeByIdQueryHandler(new InMemoryRecipeRepository(recipe),
            new FixedCurrentUser(RecipeBuilder.OwnerId));

        var dto = await handler.Handle(new GetRecipeByIdQuery(recipe.Id), CancellationToken.None);

        dto.Id.Should().Be(recipe.Id);
        dto.Steps.Should().HaveCount(7);
        dto.Dependencies.Should().ContainSingle(d => d.PredecessorCode == "S2" && d.SuccessorCode == "S3");
        dto.HasBlueprint.Should().BeFalse();
    }
}
