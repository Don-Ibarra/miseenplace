using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Commands.CompleteSessionStep;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.UnitTests.Builders;
using MiseEnPlace.UnitTests.Fakes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class CompleteSessionStepCommandHandlerTests
{
    private static readonly DateTimeOffset T = RecipeBuilder.GoldenTargetUtc;
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    private readonly Recipe _recipe = new RecipeBuilder()
        .WithStep("A", 600, 600)
        .WithStep("B", 300, 60, "A")
        .Build();

    private readonly FakeTimeProvider _time = new(Now);
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly RecordingKitchenPassNotifier _notifier = new();
    private readonly KitchenSession _session;

    public CompleteSessionStepCommandHandlerTests()
    {
        _session = KitchenSession.Create(_recipe, T, Now);
        _session.Start(Now);
    }

    private Guid StepId(string code) => RecipeBuilder.StepIdOf(_recipe, code);

    private CompleteSessionStepCommandHandler Handler() =>
        new(new InMemoryKitchenSessionRepository(_session), _unitOfWork, new FixedCurrentUser(RecipeBuilder.OwnerId),
            _notifier, _time, NullLogger<CompleteSessionStepCommandHandler>.Instance);

    [Fact]
    public async Task Handle_NotifiesStepCompletedThenDependencyResolved()
    {
        _session.StartStep(StepId("A"), Now);
        _time.Advance(TimeSpan.FromMinutes(10));

        var dto = await Handler().Handle(new CompleteSessionStepCommand(_session.Id, StepId("A")),
            CancellationToken.None);

        dto.Status.Should().Be(ScheduledStepStatus.Done);
        _unitOfWork.SaveChangesCount.Should().Be(1);
        _notifier.Events.Should().HaveCount(2);
        var completed = _notifier.Events[0].Should().BeOfType<StepCompletedEvent>().Subject;
        completed.StepCode.Should().Be("A");
        completed.ActualEndUtc.Should().Be(_time.GetUtcNow());
        completed.UnblockedStepCodes.Should().Equal("B");
        var resolved = _notifier.Events[1].Should().BeOfType<DependencyResolvedEvent>().Subject;
        resolved.StepId.Should().Be(StepId("B"));
        resolved.StepCode.Should().Be("B");
        resolved.ResolvedByStepCode.Should().Be("A");
        resolved.PlannedStartUtc.Should().Be(T.AddSeconds(-300));
    }

    [Fact]
    public async Task Handle_LastStep_NotifiesSessionCompleted()
    {
        _session.StartStep(StepId("A"), Now);
        _session.CompleteStep(StepId("A"), Now.AddMinutes(10));
        _session.StartStep(StepId("B"), Now.AddMinutes(10));
        var finishedAt = T.AddSeconds(45);
        _time.SetUtcNow(finishedAt);

        await Handler().Handle(new CompleteSessionStepCommand(_session.Id, StepId("B")), CancellationToken.None);

        _notifier.Events.Should().HaveCount(2);
        _notifier.Events[0].Should().BeOfType<StepCompletedEvent>()
            .Which.UnblockedStepCodes.Should().BeEmpty();
        var sessionCompleted = _notifier.Events[1].Should().BeOfType<SessionCompletedEvent>().Subject;
        sessionCompleted.Should().Be(new SessionCompletedEvent(_session.Id, finishedAt, T, 45));
        _session.Status.Should().Be(KitchenSessionStatus.Completed);
    }

    [Fact]
    public async Task Handle_NotifierThrows_DoesNotPropagate()
    {
        _session.StartStep(StepId("A"), Now);
        _notifier.ThrowOnNotify = new InvalidOperationException("SignalR caído");

        var dto = await Handler().Handle(new CompleteSessionStepCommand(_session.Id, StepId("A")),
            CancellationToken.None);

        dto.Status.Should().Be(ScheduledStepStatus.Done);
        _unitOfWork.SaveChangesCount.Should().Be(1);
        _notifier.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_UnknownStepInRoute_ThrowsNotFound()
    {
        var act = () => Handler().Handle(new CompleteSessionStepCommand(_session.Id, Guid.CreateVersion7()),
            CancellationToken.None);

        (await act.Should().ThrowAsync<NotFoundException>()).Which.ResourceName.Should().Be("CookingStep");
        _unitOfWork.SaveChangesCount.Should().Be(0);
    }
}
