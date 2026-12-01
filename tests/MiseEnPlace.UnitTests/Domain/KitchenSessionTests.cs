using FluentAssertions;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Scheduling.Exceptions;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.Domain.Sessions.Exceptions;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

public class KitchenSessionTests
{
    private static readonly DateTimeOffset T = RecipeBuilder.GoldenTargetUtc;
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

    private static ScheduledStep StepOf(KitchenSession session, string code) =>
        session.Steps.Single(s => s.Code == code);

    [Fact]
    public void Create_InfeasibleSchedule_ThrowsThermalWindowViolation()
    {
        var recipe = RecipeBuilder.GoldenCaseB(holdingWindowSeconds: 30);

        var act = () => KitchenSession.Create(recipe, T, Now);

        act.Should().Throw<ThermalWindowViolationException>()
            .Which.Violations.Should().ContainSingle().Which.ExcessSeconds.Should().Be(30);
    }

    [Fact]
    public void Create_PlanStartInPast_ThrowsTargetServeTimeTooSoonWithEarliestTime()
    {
        var now = new DateTimeOffset(2026, 12, 10, 20, 50, 0, TimeSpan.Zero);

        var act = () => KitchenSession.Create(RecipeBuilder.GoldenCaseA(), T, now);

        act.Should().Throw<TargetServeTimeTooSoonException>()
            .Which.EarliestFeasibleServeTimeUtc.Should().Be(now.AddSeconds(1920));
    }

    [Fact]
    public void Create_SnapshotsPlannedTimesFromSchedule()
    {
        var recipe = RecipeBuilder.GoldenCaseA();

        var session = KitchenSession.Create(recipe, T, Now);

        session.Status.Should().Be(KitchenSessionStatus.Planned);
        session.RecipeId.Should().Be(recipe.Id);
        session.OwnerId.Should().Be(recipe.OwnerId);
        session.RecipeName.Should().Be("Lomo, puré y demi-glace");
        session.TargetServeTimeUtc.Should().Be(T);
        session.PlanStartUtc.Should().Be(new DateTimeOffset(2026, 12, 10, 20, 28, 0, TimeSpan.Zero));
        session.MakespanSeconds.Should().Be(1920);
        session.CreatedAtUtc.Should().Be(Now);
        session.Steps.Should().HaveCount(7).And.OnlyContain(s =>
            s.SessionId == session.Id && s.Status == ScheduledStepStatus.Pending);

        var s5 = StepOf(session, "S5");
        s5.StepId.Should().Be(RecipeBuilder.StepIdOf(recipe, "S5"));
        s5.Name.Should().Be("Terminar lomo en horno");
        s5.Station.Should().Be(KitchenStation.Hot);
        s5.DurationSeconds.Should().Be(480);
        s5.HoldingWindowSeconds.Should().Be(60);
        s5.StartOffsetSeconds.Should().Be(1020);
        s5.PlannedStartUtc.Should().Be(new DateTimeOffset(2026, 12, 10, 20, 45, 0, TimeSpan.Zero));
        s5.PlannedEndUtc.Should().Be(new DateTimeOffset(2026, 12, 10, 20, 53, 0, TimeSpan.Zero));
        s5.IsCritical.Should().BeFalse();
        s5.PredecessorStepIds.Should().Equal(RecipeBuilder.StepIdOf(recipe, "S4"));
        StepOf(session, "S7").IsCritical.Should().BeTrue();
    }

    [Fact]
    public void Start_FromRunning_ThrowsInvalidSessionState()
    {
        var session = KitchenSession.Create(RecipeBuilder.GoldenCaseA(), T, Now);
        session.Start(Now);

        var act = () => session.Start(Now);

        session.Status.Should().Be(KitchenSessionStatus.Running);
        session.StartedAtUtc.Should().Be(Now);
        var exception = act.Should().Throw<InvalidSessionStateException>().Which;
        exception.Extensions["currentStatus"].Should().Be("Running");
        exception.Extensions["attemptedAction"].Should().Be("Start");
    }

    [Fact]
    public void StartStep_WithPendingPredecessor_ThrowsStepNotReady()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var session = KitchenSession.Create(recipe, T, Now);
        session.Start(Now);

        var act = () => session.StartStep(RecipeBuilder.StepIdOf(recipe, "S7"), Now);

        var exception = act.Should().Throw<StepNotReadyException>().Which;
        exception.Extensions["stepCode"].Should().Be("S7");
        exception.PendingPredecessors.Should().Equal("S1", "S3", "S6");
        StepOf(session, "S7").Status.Should().Be(ScheduledStepStatus.Pending);
    }

    [Fact]
    public void CompleteStep_UnblocksSuccessorWhenAllPredecessorsDone()
    {
        var recipe = RecipeBuilder.GoldenCaseB(holdingWindowSeconds: 60);
        var session = KitchenSession.Create(recipe, T, Now);
        var planStart = session.PlanStartUtc;
        session.Start(planStart);

        var started = session.StartStep(RecipeBuilder.StepIdOf(recipe, "P"), planStart.AddSeconds(5));
        var afterP = session.CompleteStep(RecipeBuilder.StepIdOf(recipe, "P"), planStart.AddSeconds(605));
        session.StartStep(RecipeBuilder.StepIdOf(recipe, "Q"), planStart.AddSeconds(606));
        var afterQ = session.CompleteStep(RecipeBuilder.StepIdOf(recipe, "Q"), planStart.AddSeconds(666));

        started.DeviationSeconds.Should().Be(5);
        started.Step.ActualStartUtc.Should().Be(planStart.AddSeconds(5));
        afterP.Step.ActualEndUtc.Should().Be(planStart.AddSeconds(605));
        afterP.UnblockedSteps.Select(s => s.Code).Should().Equal("Q");
        afterP.SessionCompleted.Should().BeFalse();
        afterP.ServeDeviationSeconds.Should().BeNull();
        afterQ.UnblockedSteps.Select(s => s.Code).Should().Equal("R");
        session.Status.Should().Be(KitchenSessionStatus.Running);
    }

    [Fact]
    public void CompleteStep_LastStep_CompletesSessionWithServeDeviation()
    {
        var recipe = new RecipeBuilder().WithStep("UNICO", 90).Build();
        var session = KitchenSession.Create(recipe, T, Now);
        var stepId = RecipeBuilder.StepIdOf(recipe, "UNICO");
        session.Start(Now);
        session.StartStep(stepId, T.AddSeconds(-75));

        var result = session.CompleteStep(stepId, T.AddSeconds(15));

        result.SessionCompleted.Should().BeTrue();
        result.ServeDeviationSeconds.Should().Be(15);
        result.UnblockedSteps.Should().BeEmpty();
        session.Status.Should().Be(KitchenSessionStatus.Completed);
        session.CompletedAtUtc.Should().Be(T.AddSeconds(15));
    }

    [Fact]
    public void Cancel_Completed_ThrowsInvalidSessionState()
    {
        var recipe = new RecipeBuilder().WithStep("UNICO", 90).Build();
        var session = KitchenSession.Create(recipe, T, Now);
        var stepId = RecipeBuilder.StepIdOf(recipe, "UNICO");
        session.Start(Now);
        session.StartStep(stepId, Now);
        session.CompleteStep(stepId, Now.AddSeconds(90));

        var act = () => session.Cancel(Now.AddMinutes(5));

        act.Should().Throw<InvalidSessionStateException>()
            .Which.Extensions["attemptedAction"].Should().Be("Cancel");
        session.Status.Should().Be(KitchenSessionStatus.Completed);
        session.CancelledAtUtc.Should().BeNull();
    }
}
