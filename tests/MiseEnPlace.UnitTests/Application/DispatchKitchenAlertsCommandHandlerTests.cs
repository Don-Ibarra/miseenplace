using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using MiseEnPlace.Application.Common.Options;
using MiseEnPlace.Application.Sessions.Commands.DispatchKitchenAlerts;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.UnitTests.Builders;
using MiseEnPlace.UnitTests.Fakes;
using Xunit;

namespace MiseEnPlace.UnitTests.Application;

public class DispatchKitchenAlertsCommandHandlerTests
{
    private static readonly DateTimeOffset T = RecipeBuilder.GoldenTargetUtc;
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_MapsEachAlertTypeToItsEvent()
    {
        // A (600 s, sin ventana térmica) → B (60 s): makespan 660 s, ambos críticos.
        var recipe = new RecipeBuilder().WithStep("A", 600, 0).WithStep("B", 60, 60, "A").Build();
        var stepA = RecipeBuilder.StepIdOf(recipe, "A");
        var stepB = RecipeBuilder.StepIdOf(recipe, "B");
        var session = KitchenSession.Create(recipe, T, Now);
        session.Start(Now);
        var planStart = session.PlanStartUtc;

        var time = new FakeTimeProvider(Now);
        var notifier = new RecordingKitchenPassNotifier();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DispatchKitchenAlertsCommandHandler(new InMemoryKitchenSessionRepository(session),
            unitOfWork, notifier, time,
            Options.Create(new KitchenPassOptions { UpcomingLeadSeconds = 120, DelayToleranceSeconds = 60 }),
            NullLogger<DispatchKitchenAlertsCommandHandler>.Instance);

        time.SetUtcNow(planStart.AddSeconds(-60));
        var upcoming = await handler.Handle(new DispatchKitchenAlertsCommand(), CancellationToken.None);

        time.SetUtcNow(planStart.AddSeconds(90));
        var dueAndDelayed = await handler.Handle(new DispatchKitchenAlertsCommand(), CancellationToken.None);

        session.StartStep(stepA, planStart.AddSeconds(90));
        var completedAt = planStart.AddSeconds(700);
        session.CompleteStep(stepA, completedAt);
        time.SetUtcNow(completedAt.AddSeconds(10));
        var holdingAndB = await handler.Handle(new DispatchKitchenAlertsCommand(), CancellationToken.None);

        upcoming.Should().Be(1);
        dueAndDelayed.Should().Be(2);
        holdingAndB.Should().Be(3);
        unitOfWork.SaveChangesCount.Should().Be(3);
        notifier.Events.Should().BeEquivalentTo(
            new object[]
            {
                new StepUpcomingEvent(session.Id, stepA, "A", "Paso A", KitchenStation.Hot, planStart, 60),
                new StepDueEvent(session.Id, stepA, "A", "Paso A", KitchenStation.Hot, planStart, true, []),
                new CriticalStepDelayedEvent(session.Id, stepA, "A", KitchenStation.Hot, planStart, 90,
                    T.AddSeconds(90)),
                new HoldingWindowExceededEvent(session.Id, stepA, "A", KitchenStation.Hot, completedAt, 0, 10, ["B"]),
                new StepDueEvent(session.Id, stepB, "B", "Paso B", KitchenStation.Hot, planStart.AddSeconds(600),
                    true, []),
                new CriticalStepDelayedEvent(session.Id, stepB, "B", KitchenStation.Hot, planStart.AddSeconds(600),
                    110, T.AddSeconds(110)),
            },
            options => options.WithStrictOrdering().RespectingRuntimeTypes().ComparingRecordsByMembers());
    }

    [Fact]
    public async Task Handle_NoRunningSessions_EmitsNothing()
    {
        var notifier = new RecordingKitchenPassNotifier();
        var handler = new DispatchKitchenAlertsCommandHandler(new InMemoryKitchenSessionRepository(),
            new FakeUnitOfWork(), notifier, new FakeTimeProvider(Now), Options.Create(new KitchenPassOptions()),
            NullLogger<DispatchKitchenAlertsCommandHandler>.Instance);

        var emitted = await handler.Handle(new DispatchKitchenAlertsCommand(), CancellationToken.None);

        emitted.Should().Be(0);
        notifier.Events.Should().BeEmpty();
    }
}
