using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Sessions;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

public class KitchenSessionAlertsTests
{
    private static readonly KitchenAlertSettings Settings = new(UpcomingLeadSeconds: 60, DelayToleranceSeconds: 30);
    private static readonly DateTimeOffset T = RecipeBuilder.GoldenTargetUtc;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 20, 0, 0, TimeSpan.Zero));

    private static DateTimeOffset At(int hour, int minute, int second = 0) =>
        new(2026, 12, 10, hour, minute, second, TimeSpan.Zero);

    private (Recipe Recipe, KitchenSession Session) RunningSession(Recipe recipe)
    {
        var session = KitchenSession.Create(recipe, T, _time.GetUtcNow());
        session.Start(_time.GetUtcNow());
        return (recipe, session);
    }

    private IReadOnlyList<KitchenAlert> CollectAt(KitchenSession session, DateTimeOffset now)
    {
        _time.SetUtcNow(now);
        return session.CollectDueAlerts(_time.GetUtcNow(), Settings);
    }

    [Fact]
    public void CollectDueAlerts_LeadWindow_EmitsStepUpcomingOnce()
    {
        var (_, session) = RunningSession(RecipeBuilder.GoldenCaseA());

        var beforeWindow = CollectAt(session, At(20, 26, 59));
        var inWindow = CollectAt(session, At(20, 27, 30));
        var stillInWindow = CollectAt(session, At(20, 27, 40));

        beforeWindow.Should().BeEmpty();
        var alert = inWindow.Should().ContainSingle().Subject;
        alert.Type.Should().Be(KitchenAlertType.StepUpcoming);
        alert.StepCode.Should().Be("S1");
        alert.StepName.Should().Be("Reducir demi-glace");
        alert.Station.Should().Be(KitchenStation.Sauce);
        alert.PlannedStartUtc.Should().Be(At(20, 28));
        alert.Seconds.Should().Be(30);
        alert.RelatedStepCodes.Should().BeEmpty();
        stillInWindow.Should().BeEmpty();
    }

    [Fact]
    public void CollectDueAlerts_AtPlannedStart_EmitsStepDueWithBlockedBy()
    {
        var (recipe, session) = RunningSession(RecipeBuilder.GoldenCaseA());
        session.StartStep(RecipeBuilder.StepIdOf(recipe, "S1"), At(20, 28));
        session.CompleteStep(RecipeBuilder.StepIdOf(recipe, "S1"), At(20, 58));

        var alerts = CollectAt(session, At(20, 58));

        var due = alerts.Single(a => a.StepCode == "S7" && a.Type == KitchenAlertType.StepDue);
        due.Seconds.Should().Be(0);
        due.RelatedStepCodes.Should().Equal("S3", "S6");
        alerts.Should().NotContain(a => a.StepCode == "S7" && a.Type == KitchenAlertType.StepUpcoming);
    }

    [Fact]
    public void CollectDueAlerts_LateTick_SkipsUpcomingEmitsDue()
    {
        var (_, session) = RunningSession(RecipeBuilder.GoldenCaseA());

        var first = CollectAt(session, At(20, 28, 5));
        var second = CollectAt(session, At(20, 28, 10));

        first.Should().ContainSingle().Which.Should().Match<KitchenAlert>(a =>
            a.Type == KitchenAlertType.StepDue && a.StepCode == "S1" && a.RelatedStepCodes.Count == 0);
        second.Should().BeEmpty();
        session.Steps.Single(s => s.Code == "S1").UpcomingNotifiedAtUtc.Should().Be(At(20, 28, 5));
    }

    [Fact]
    public void CollectDueAlerts_CriticalLate_EmitsCriticalStepDelayedAfterTolerance()
    {
        var (_, session) = RunningSession(RecipeBuilder.GoldenCaseA());

        var withinTolerance = CollectAt(session, At(20, 28, 29));
        var afterTolerance = CollectAt(session, At(20, 28, 31));

        withinTolerance.Should().NotContain(a => a.Type == KitchenAlertType.CriticalStepDelayed);
        var delayed = afterTolerance.Should().ContainSingle().Subject;
        delayed.Type.Should().Be(KitchenAlertType.CriticalStepDelayed);
        delayed.StepCode.Should().Be("S1");
        delayed.Seconds.Should().Be(31);
    }

    [Fact]
    public void CollectDueAlerts_NonCriticalLate_DoesNotEmitDelay()
    {
        var (_, session) = RunningSession(RecipeBuilder.GoldenCaseA());

        var alerts = CollectAt(session, At(20, 40));

        alerts.Should().Contain(a => a.StepCode == "S2" && a.Type == KitchenAlertType.StepDue);
        alerts.Should().NotContain(a => a.StepCode == "S2" && a.Type == KitchenAlertType.CriticalStepDelayed);
        alerts.Should().Contain(a => a.StepCode == "S1" && a.Type == KitchenAlertType.CriticalStepDelayed);
    }

    [Fact]
    public void CollectDueAlerts_DoneOutputWaiting_EmitsHoldingWindowExceeded()
    {
        var (recipe, session) = RunningSession(RecipeBuilder.GoldenCaseB(holdingWindowSeconds: 60));
        var p = RecipeBuilder.StepIdOf(recipe, "P");
        var doneAt = session.PlanStartUtc.AddSeconds(600);
        session.StartStep(p, session.PlanStartUtc);
        session.CompleteStep(p, doneAt);

        var atLimit = CollectAt(session, doneAt.AddSeconds(60));
        var pastLimit = CollectAt(session, doneAt.AddSeconds(61.5));

        atLimit.Should().NotContain(a => a.Type == KitchenAlertType.HoldingWindowExceeded);
        var exceeded = pastLimit.Should().ContainSingle(a => a.Type == KitchenAlertType.HoldingWindowExceeded).Subject;
        exceeded.StepCode.Should().Be("P");
        exceeded.Seconds.Should().Be(1);
        exceeded.RelatedStepCodes.Should().Equal("Q", "R");
    }

    [Fact]
    public void CollectDueAlerts_CalledRepeatedly_IsIdempotent()
    {
        var (_, session) = RunningSession(RecipeBuilder.GoldenCaseA());
        var collected = new List<KitchenAlert>();

        for (var now = At(20, 0); now <= At(21, 30); now = now.AddSeconds(7))
        {
            collected.AddRange(CollectAt(session, now));
            CollectAt(session, now).Should().BeEmpty();
        }

        collected.GroupBy(a => (a.StepId, a.Type)).Should().OnlyContain(g => g.Count() == 1);
        collected.Count(a => a.Type == KitchenAlertType.StepDue).Should().Be(7);
        collected.Count(a => a.Type == KitchenAlertType.CriticalStepDelayed).Should().Be(2);
    }

    [Fact]
    public void CollectDueAlerts_SessionNotRunning_ReturnsEmpty()
    {
        var planned = KitchenSession.Create(RecipeBuilder.GoldenCaseA(), T, _time.GetUtcNow());
        var (_, cancelled) = RunningSession(RecipeBuilder.GoldenCaseA());
        cancelled.Cancel(_time.GetUtcNow());

        CollectAt(planned, At(20, 30)).Should().BeEmpty();
        CollectAt(cancelled, At(20, 30)).Should().BeEmpty();
        cancelled.Status.Should().Be(KitchenSessionStatus.Cancelled);
        cancelled.CancelledAtUtc.Should().Be(At(20, 0));
        planned.Steps.Should().OnlyContain(s => s.DueNotifiedAtUtc == null);
    }
}
