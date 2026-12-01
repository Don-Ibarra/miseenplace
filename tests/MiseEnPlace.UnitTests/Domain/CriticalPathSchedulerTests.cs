using FluentAssertions;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Scheduling;
using MiseEnPlace.Domain.Scheduling.Exceptions;
using MiseEnPlace.UnitTests.Builders;
using Xunit;

namespace MiseEnPlace.UnitTests.Domain;

public class CriticalPathSchedulerTests
{
    private static readonly DateTimeOffset T = RecipeBuilder.GoldenTargetUtc;

    private static DateTimeOffset At(int hour, int minute) => new(2026, 12, 10, hour, minute, 0, TimeSpan.Zero);

    private static StepSchedule Of(ScheduleResult result, string code) => result.Steps.Single(s => s.Code == code);

    [Fact]
    public void Compute_GoldenCaseA_ReturnsExpectedOffsets()
    {
        var result = RecipeBuilder.GoldenCaseA().BuildSchedule(T);

        result.MakespanSeconds.Should().Be(1920);
        result.TargetServeTimeUtc.Should().Be(T);
        result.PlanStartUtc.Should().Be(At(20, 28));
        result.Steps.Select(s => s.Code).Should().Equal("S1", "S2", "S4", "S5", "S3", "S6", "S7");

        var expected = new (string Code, int Es, int Ls, int Lf, int Slack, bool Critical, int Sbs, DateTimeOffset Start, DateTimeOffset End)[]
        {
            ("S1", 0, 0, 1800, 0, true, 1920, At(20, 28), At(20, 58)),
            ("S2", 0, 300, 1500, 300, false, 1620, At(20, 33), At(20, 53)),
            ("S4", 0, 780, 1020, 780, false, 1140, At(20, 41), At(20, 45)),
            ("S5", 240, 1020, 1500, 780, false, 900, At(20, 45), At(20, 53)),
            ("S3", 1200, 1500, 1800, 300, false, 420, At(20, 53), At(20, 58)),
            ("S6", 720, 1500, 1800, 780, false, 420, At(20, 53), At(20, 58)),
            ("S7", 1800, 1800, 1920, 0, true, 120, At(20, 58), At(21, 0)),
        };
        foreach (var row in expected)
        {
            var step = Of(result, row.Code);
            step.EarliestStartOffsetSeconds.Should().Be(row.Es, row.Code);
            step.StartOffsetSeconds.Should().Be(row.Ls, row.Code);
            step.EndOffsetSeconds.Should().Be(row.Lf, row.Code);
            step.SlackSeconds.Should().Be(row.Slack, row.Code);
            step.IsCritical.Should().Be(row.Critical, row.Code);
            step.SecondsBeforeServe.Should().Be(row.Sbs, row.Code);
            step.PlannedStartUtc.Should().Be(row.Start, row.Code);
            step.PlannedEndUtc.Should().Be(row.End, row.Code);
        }

        var s7 = Of(result, "S7");
        s7.PredecessorStepIds.Should().Equal(Of(result, "S1").StepId, Of(result, "S3").StepId, Of(result, "S6").StepId);
        s7.Name.Should().Be("Emplatar");
        s7.DurationSeconds.Should().Be(120);
        s7.HoldingWindowSeconds.Should().Be(60);
    }

    [Fact]
    public void Compute_GoldenCaseA_CriticalPathIsS1S7()
    {
        var result = RecipeBuilder.GoldenCaseA().BuildSchedule(T);

        result.CriticalPath.Should().Equal(Of(result, "S1").StepId, Of(result, "S7").StepId);
        result.Violations.Should().BeEmpty();
        result.IsFeasible.Should().BeTrue();
    }

    [Fact]
    public void Compute_GoldenCaseA_AllSinksEndAtTarget()
    {
        var recipe = RecipeBuilder.GoldenCaseA();
        var result = recipe.BuildSchedule(T);
        var stepsWithSuccessors = recipe.Dependencies.Select(d => d.PredecessorStepId).ToHashSet();

        var sinks = result.Steps.Where(s => !stepsWithSuccessors.Contains(s.StepId)).ToList();

        sinks.Should().NotBeEmpty();
        sinks.Should().OnlyContain(s => s.PlannedEndUtc == T && s.EndOffsetSeconds == result.MakespanSeconds);
    }

    [Fact]
    public void Compute_GoldenCaseB_ReportsThermalViolation()
    {
        var result = RecipeBuilder.GoldenCaseB(holdingWindowSeconds: 30).BuildSchedule(T);

        result.MakespanSeconds.Should().Be(780);
        result.PlanStartUtc.Should().Be(At(20, 47));
        result.Steps.Select(s => (s.Code, s.EarliestStartOffsetSeconds, s.StartOffsetSeconds))
            .Should().Equal(("P", 0, 0), ("Q", 600, 600), ("R", 660, 660));
        result.CriticalPath.Should().Equal(Of(result, "P").StepId, Of(result, "Q").StepId, Of(result, "R").StepId);
        result.Violations.Should().ContainSingle().Which.Should().Be(new ThermalViolation(
            Of(result, "P").StepId, "P", Of(result, "R").StepId, "R",
            WaitSeconds: 60, HoldingWindowSeconds: 30, ExcessSeconds: 30));
        result.IsFeasible.Should().BeFalse();
    }

    [Fact]
    public void Compute_GoldenCaseBPrime_WaitEqualToWindowIsFeasible()
    {
        var result = RecipeBuilder.GoldenCaseB(holdingWindowSeconds: 60).BuildSchedule(T);

        result.Violations.Should().BeEmpty();
        result.IsFeasible.Should().BeTrue();
    }

    [Fact]
    public void Compute_SingleStep_StartsAtPlanStart()
    {
        var result = new RecipeBuilder().WithStep("UNICO", 90).Build().BuildSchedule(T);

        result.MakespanSeconds.Should().Be(90);
        result.PlanStartUtc.Should().Be(T.AddSeconds(-90));
        var step = result.Steps.Should().ContainSingle().Subject;
        step.StartOffsetSeconds.Should().Be(0);
        step.IsCritical.Should().BeTrue();
        step.PlannedStartUtc.Should().Be(result.PlanStartUtc);
        result.CriticalPath.Should().Equal(step.StepId);
    }

    [Fact]
    public void Compute_IndependentSinks_ShortOneHasSlack()
    {
        var result = new RecipeBuilder().WithStep("A", 100).WithStep("B", 300).Build().BuildSchedule(T);

        result.MakespanSeconds.Should().Be(300);
        var a = Of(result, "A");
        a.EarliestStartOffsetSeconds.Should().Be(0);
        a.StartOffsetSeconds.Should().Be(200);
        a.SlackSeconds.Should().Be(200);
        a.IsCritical.Should().BeFalse();
        Of(result, "B").IsCritical.Should().BeTrue();
        result.Steps.Should().OnlyContain(s => s.PlannedEndUtc == T);
        result.CriticalPath.Should().Equal(Of(result, "B").StepId);
    }

    [Fact]
    public void Compute_EmptyGraph_ThrowsEmptyRecipeGraph()
    {
        var act = () => CriticalPathScheduler.Compute([], [], T);

        act.Should().Throw<EmptyRecipeGraphException>();
        new RecipeBuilder().Build().Invoking(r => r.BuildSchedule(T)).Should().Throw<EmptyRecipeGraphException>();
    }

    [Fact]
    public void Compute_SameInputTwice_ReturnsIdenticalResult()
    {
        var recipe = RecipeBuilder.GoldenCaseA();

        var first = CriticalPathScheduler.Compute(recipe.Steps, recipe.Dependencies, T);
        var second = CriticalPathScheduler.Compute(recipe.Steps, recipe.Dependencies, T);

        second.Should().BeEquivalentTo(first, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Compute_200StepChain_MakespanIsSumOfDurations()
    {
        var builder = new RecipeBuilder();
        for (var i = 0; i < 200; i++)
        {
            builder = i == 0
                ? builder.WithStep($"C{i:D3}", i + 1)
                : builder.WithStep($"C{i:D3}", i + 1, 600, $"C{i - 1:D3}");
        }

        var result = builder.Build().BuildSchedule(T);

        result.MakespanSeconds.Should().Be(200 * 201 / 2);
        result.CriticalPath.Should().HaveCount(200);
        result.Steps.Should().OnlyContain(s => s.IsCritical);
        result.Steps[^1].PlannedEndUtc.Should().Be(T);
    }
}
