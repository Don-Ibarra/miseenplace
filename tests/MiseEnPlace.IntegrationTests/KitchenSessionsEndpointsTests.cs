using System.Net;
using FluentAssertions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.IntegrationTests.Infrastructure;
using MiseEnPlace.Presentation.Contracts;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class KitchenSessionsEndpointsTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    [Fact]
    public async Task Post_FeasiblePlan_Returns201()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateGoldenCaseAAsync();
        var target = GoldenCases.ServeInOneHour();

        using var response = await chef.PostAsync("/api/v1/kitchen-sessions",
            new CreateKitchenSessionRequest(recipe.Id, target));

        var session = await AuthenticatedClient.ReadAsync<KitchenSessionDto>(response, HttpStatusCode.Created);
        response.Headers.Location!.AbsolutePath.Should().EndWithEquivalentOf($"/api/v1/kitchen-sessions/{session.Id}");
        session.RecipeId.Should().Be(recipe.Id);
        session.RecipeName.Should().Be("Lomo, puré y demi-glace");
        session.Status.Should().Be(KitchenSessionStatus.Planned);
        session.TargetServeTimeUtc.Should().Be(target);
        session.MakespanSeconds.Should().Be(GoldenCases.AMakespanSeconds);
        session.PlanStartUtc.Should().Be(target.AddSeconds(-GoldenCases.AMakespanSeconds));
        session.Steps.Should().HaveCount(7).And.OnlyContain(s => s.Status == ScheduledStepStatus.Pending);
        session.Steps.Where(s => s.IsCritical).Select(s => s.Code).Should().BeEquivalentTo("S1", "S7");
    }

    [Fact]
    public async Task Post_TargetTooSoon_Returns422WithEarliestTime()
    {
        var chef = await ChefAsync();
        var recipe = await chef.CreateGoldenCaseAAsync();
        var target = GoldenCases.WholeSeconds(DateTimeOffset.UtcNow.AddMinutes(5));

        using var response = await chef.PostAsync("/api/v1/kitchen-sessions",
            new CreateKitchenSessionRequest(recipe.Id, target));

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity,
            "target-serve-time-too-soon");
        var earliest = problem.GetProperty("earliestFeasibleServeTimeUtc").GetDateTimeOffset();
        earliest.Should().BeAfter(target);
        earliest.Should().BeCloseTo(DateTimeOffset.UtcNow.AddSeconds(GoldenCases.AMakespanSeconds),
            TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task StartStep_BeforePredecessorDone_Returns409StepNotReady()
    {
        var chef = await ChefAsync();
        var (recipe, session) = await chef.CreateRunningGoldenSessionAsync();

        using var response = await chef.PostAsync(
            $"/api/v1/kitchen-sessions/{session.Id}/steps/{recipe.Step("S7")}/start");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "step-not-ready");
    }

    [Fact]
    public async Task FullFlow_GoldenCaseA_CompletesSession()
    {
        var chef = await ChefAsync();
        var (recipe, session) = await chef.CreateRunningGoldenSessionAsync();
        session.Status.Should().Be(KitchenSessionStatus.Running);
        session.StartedAtUtc.Should().NotBeNull();

        foreach (var code in GoldenCases.AScheduleOrder)
        {
            var started = await chef.StepActionAsync(session.Id, recipe.Step(code), "start");
            started.Status.Should().Be(ScheduledStepStatus.InProgress, code);
            started.ActualStartUtc.Should().NotBeNull();

            var completed = await chef.StepActionAsync(session.Id, recipe.Step(code), "complete");
            completed.Status.Should().Be(ScheduledStepStatus.Done, code);
            completed.ActualEndUtc.Should().NotBeNull();
        }

        var final = await chef.GetOkAsync<KitchenSessionDto>($"/api/v1/kitchen-sessions/{session.Id}");
        final.Status.Should().Be(KitchenSessionStatus.Completed);
        final.CompletedAtUtc.Should().NotBeNull();
        final.Steps.Should().OnlyContain(s => s.Status == ScheduledStepStatus.Done);

        using var afterCompletion = await chef.PostAsync($"/api/v1/kitchen-sessions/{session.Id}/cancel");
        await afterCompletion.ShouldBeProblemAsync(HttpStatusCode.Conflict, "invalid-session-state");
    }

    [Fact]
    public async Task Concurrency_TwoCompletesSameStep_OneReturns409()
    {
        var chef = await ChefAsync();
        var (recipe, session) = await chef.CreateRunningGoldenSessionAsync();
        var stepId = recipe.Step("S1");
        await chef.StepActionAsync(session.Id, stepId, "start");
        var path = $"/api/v1/kitchen-sessions/{session.Id}/steps/{stepId}/complete";

        var responses = await Task.WhenAll(chef.PostAsync(path), chef.PostAsync(path));
        try
        {
            responses.Select(r => r.StatusCode).Should()
                .BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);

            // Según quién llegue primero, el perdedor ve el xmin cambiado o el paso ya terminado: ambos son 409.
            var loser = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
            var code = (await loser.Content.ReadAsStringAsync()).Contains("concurrency-conflict", StringComparison.Ordinal)
                ? "concurrency-conflict"
                : "invalid-step-state";
            await loser.ShouldBeProblemAsync(HttpStatusCode.Conflict, code);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        var final = await chef.GetOkAsync<KitchenSessionDto>($"/api/v1/kitchen-sessions/{session.Id}");
        final.Steps.Single(s => s.StepId == stepId).Status.Should().Be(ScheduledStepStatus.Done);
    }
}
