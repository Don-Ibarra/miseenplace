using System.Net;
using FluentAssertions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.IntegrationTests.Infrastructure;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class ScheduleEndpointTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    private static readonly DateTimeOffset Target = GoldenCases.WholeSeconds(DateTimeOffset.UtcNow.AddDays(1));

    private static string SchedulePath(Guid recipeId) =>
        $"/api/v1/recipes/{recipeId}/schedule?targetServeTimeUtc={Uri.EscapeDataString(Target.ToString("O"))}";

    [Fact]
    public async Task GetSchedule_GoldenCaseA_MatchesSpec()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateGoldenCaseAAsync();

        var schedule = await chef.GetOkAsync<ScheduleDto>(SchedulePath(recipe.Id));

        schedule.RecipeId.Should().Be(recipe.Id);
        schedule.TargetServeTimeUtc.Should().Be(Target);
        schedule.MakespanSeconds.Should().Be(GoldenCases.AMakespanSeconds);
        schedule.PlanStartUtc.Should().Be(Target.AddSeconds(-GoldenCases.AMakespanSeconds));
        schedule.IsFeasible.Should().BeTrue();
        schedule.Violations.Should().BeEmpty();
        schedule.CriticalPath.Should().Equal("S1", "S7");
        schedule.Steps.Select(s => s.Code).Should().Equal(GoldenCases.AScheduleOrder);

        var expected = new (string Code, int Es, int Ls, int Lf, int Slack, bool Critical, int Sbs)[]
        {
            ("S1", 0, 0, 1800, 0, true, 1920),
            ("S2", 0, 300, 1500, 300, false, 1620),
            ("S4", 0, 780, 1020, 780, false, 1140),
            ("S5", 240, 1020, 1500, 780, false, 900),
            ("S3", 1200, 1500, 1800, 300, false, 420),
            ("S6", 720, 1500, 1800, 780, false, 420),
            ("S7", 1800, 1800, 1920, 0, true, 120),
        };
        foreach (var row in expected)
        {
            var step = schedule.Steps.Single(s => s.Code == row.Code);
            step.StepId.Should().Be(recipe.Step(row.Code));
            step.EarliestStartOffsetSeconds.Should().Be(row.Es, row.Code);
            step.StartOffsetSeconds.Should().Be(row.Ls, row.Code);
            step.EndOffsetSeconds.Should().Be(row.Lf, row.Code);
            step.SlackSeconds.Should().Be(row.Slack, row.Code);
            step.IsCritical.Should().Be(row.Critical, row.Code);
            step.SecondsBeforeServe.Should().Be(row.Sbs, row.Code);
            step.PlannedStartUtc.Should().Be(schedule.PlanStartUtc.AddSeconds(row.Ls), row.Code);
            step.PlannedEndUtc.Should().Be(schedule.PlanStartUtc.AddSeconds(row.Lf), row.Code);
        }

        schedule.Steps.Single(s => s.Code == "S7").PredecessorCodes.Should().Equal("S1", "S3", "S6");
    }

    [Fact]
    public async Task GetSchedule_GoldenCaseB_ReturnsInfeasibleWithViolations()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateRecipeAsync("Bifurcación con salsa", GoldenCases.B(holdingWindowSeconds: 30));

        var schedule = await chef.GetOkAsync<ScheduleDto>(SchedulePath(recipe.Id));

        schedule.MakespanSeconds.Should().Be(780);
        schedule.IsFeasible.Should().BeFalse();
        schedule.CriticalPath.Should().Equal("P", "Q", "R");
        schedule.Violations.Should().ContainSingle()
            .Which.Should().Be(new ThermalViolationDto("P", "R", WaitSeconds: 60, HoldingWindowSeconds: 30,
                ExcessSeconds: 30));
    }

    [Fact]
    public async Task GetSchedule_MissingTarget_Returns400()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateGoldenCaseAAsync();

        using var response = await chef.GetAsync($"/api/v1/recipes/{recipe.Id}/schedule");

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "validation-failed");
        problem.ErrorKeys().Should().Contain("targetServeTimeUtc");
    }
}
