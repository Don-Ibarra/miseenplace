using FluentAssertions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Commands.DeleteRecipe;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.UnitTests.Builders;
using MiseEnPlace.UnitTests.Fakes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class DeleteRecipeCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_WithRunningSession_ThrowsRecipeHasActiveSessions()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var session = KitchenSession.Create(recipe, RecipeBuilder.GoldenTargetUtc, Now);
        session.Start(Now);
        var recipes = new InMemoryRecipeRepository(recipe);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteRecipeCommandHandler(recipes, new InMemoryKitchenSessionRepository(session),
            unitOfWork, new FixedCurrentUser(RecipeBuilder.OwnerId));

        var act = () => handler.Handle(new DeleteRecipeCommand(recipe.Id), CancellationToken.None);

        (await act.Should().ThrowAsync<RecipeHasActiveSessionsException>())
            .Which.ActiveSessionIds.Should().Equal(session.Id);
        recipes.Items.Should().ContainSingle();
        unitOfWork.SaveChangesCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithOnlyFinishedSessions_RemovesRecipe()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var session = KitchenSession.Create(recipe, RecipeBuilder.GoldenTargetUtc, Now);
        session.Cancel(Now);
        var recipes = new InMemoryRecipeRepository(recipe);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteRecipeCommandHandler(recipes, new InMemoryKitchenSessionRepository(session),
            unitOfWork, new FixedCurrentUser(RecipeBuilder.OwnerId));

        await handler.Handle(new DeleteRecipeCommand(recipe.Id), CancellationToken.None);

        recipes.Items.Should().BeEmpty();
        unitOfWork.SaveChangesCount.Should().Be(1);
    }
}
