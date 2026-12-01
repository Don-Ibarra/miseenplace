using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using MiseEnPlace.Application.Sessions.Commands.CreateKitchenSession;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Scheduling.Exceptions;
using MiseEnPlace.UnitTests.Builders;
using MiseEnPlace.UnitTests.Fakes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class CreateKitchenSessionCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    private readonly InMemoryKitchenSessionRepository _sessions = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private CreateKitchenSessionCommandHandler HandlerFor(Recipe recipe) =>
        new(new InMemoryRecipeRepository(recipe), _sessions, _unitOfWork,
            new FixedCurrentUser(RecipeBuilder.OwnerId), new FakeTimeProvider(Now));

    [Fact]
    public async Task Handle_FeasiblePlan_PersistsSnapshot()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        // Hora de servicio con offset de Buenos Aires: el handler la normaliza a UTC.
        var target = RecipeBuilder.GoldenTargetUtc.ToOffset(TimeSpan.FromHours(-3));

        var dto = await HandlerFor(recipe).Handle(new CreateKitchenSessionCommand(recipe.Id, target),
            CancellationToken.None);

        var stored = _sessions.Items.Should().ContainSingle().Subject;
        _unitOfWork.SaveChangesCount.Should().Be(1);
        stored.Id.Should().Be(dto.Id);
        stored.OwnerId.Should().Be(RecipeBuilder.OwnerId);
        dto.Status.Should().Be(KitchenSessionStatus.Planned);
        dto.RecipeName.Should().Be("Lomo, puré y demi-glace");
        dto.TargetServeTimeUtc.Should().Be(RecipeBuilder.GoldenTargetUtc);
        dto.TargetServeTimeUtc.Offset.Should().Be(TimeSpan.Zero);
        dto.MakespanSeconds.Should().Be(1920);
        dto.Steps.Should().HaveCount(7).And.OnlyContain(s => s.Status == ScheduledStepStatus.Pending);
        dto.Steps.Should().BeInAscendingOrder(s => s.PlannedStartUtc);
        dto.Steps.Single(s => s.Code == "S7").PredecessorCodes.Should().Equal("S1", "S3", "S6");
    }

    [Fact]
    public async Task Handle_InfeasiblePlan_PropagatesThermalViolation()
    {
        var recipe = RecipeBuilder.GoldenCaseB(holdingWindowSeconds: 30);

        var act = () => HandlerFor(recipe).Handle(
            new CreateKitchenSessionCommand(recipe.Id, RecipeBuilder.GoldenTargetUtc), CancellationToken.None);

        (await act.Should().ThrowAsync<ThermalWindowViolationException>())
            .Which.Violations.Should().ContainSingle().Which.ExcessSeconds.Should().Be(30);
        _sessions.Items.Should().BeEmpty();
        _unitOfWork.SaveChangesCount.Should().Be(0);
    }
}
