using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.IntegrationTests.Infrastructure;
using Xunit;

namespace MiseEnPlace.IntegrationTests;

[Collection(PostgresTestGroup.Name)]
public class KitchenPassHubTests(PostgresFixture postgres) : ApiTestBase(postgres)
{
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(10);

    private readonly List<HubConnection> _connections = [];

    [Fact]
    public async Task CompleteStep_NotifiesStepCompletedAndDependencyResolved()
    {
        var chef = await ChefAsync();
        var (recipe, session) = await chef.CreateRunningGoldenSessionAsync();
        var hot = await JoinAsync(chef, session.Id, KitchenStation.Hot);
        var pass = await JoinAsync(chef, session.Id, KitchenStation.Pass);
        var sauce = await JoinAsync(chef, session.Id, KitchenStation.Sauce);

        await chef.StepActionAsync(session.Id, recipe.Step("S2"), "start");
        await chef.StepActionAsync(session.Id, recipe.Step("S2"), "complete");

        // StepCompleted va a toda la sesión; DependencyResolved, a la estación del sucesor (Hot) y al pase.
        foreach (var station in new[] { hot, pass, sauce })
        {
            var completed = await station.StepCompleted.Task.WaitAsync(EventTimeout);
            completed.SessionId.Should().Be(session.Id);
            completed.StepCode.Should().Be("S2");
            completed.Station.Should().Be(KitchenStation.Hot);
            completed.UnblockedStepCodes.Should().Equal("S3");
        }

        foreach (var station in new[] { hot, pass })
        {
            var resolved = await station.DependencyResolved.Task.WaitAsync(EventTimeout);
            resolved.SessionId.Should().Be(session.Id);
            resolved.StepId.Should().Be(recipe.Step("S3"));
            resolved.StepCode.Should().Be("S3");
            resolved.Station.Should().Be(KitchenStation.Hot);
            resolved.ResolvedByStepCode.Should().Be("S2");
        }

        // Los eventos van en orden por conexión: si ya llegó StepCompleted y DependencyResolved no, no llega.
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        sauce.DependencyResolved.Task.IsCompleted.Should().BeFalse("la salsa no espera a S3");
    }

    [Fact]
    public async Task JoinSession_ReturnsSnapshot()
    {
        var chef = await ChefAsync();
        var (recipe, session) = await chef.CreateRunningGoldenSessionAsync();
        await chef.StepActionAsync(session.Id, recipe.Step("S1"), "start");
        var connection = await ConnectAsync(chef.AccessToken);

        var snapshot = await connection.InvokeAsync<KitchenSessionDto>("JoinSession", session.Id,
            KitchenStation.Sauce);

        snapshot.Id.Should().Be(session.Id);
        snapshot.Status.Should().Be(KitchenSessionStatus.Running);
        snapshot.Steps.Should().HaveCount(7);
        snapshot.Steps.Single(s => s.Code == "S1").Status.Should().Be(ScheduledStepStatus.InProgress);
    }

    [Fact]
    public async Task JoinSession_OtherChefsSession_ThrowsHubException()
    {
        var owner = await ChefAsync();
        var intruder = await ChefAsync();
        var (_, session) = await owner.CreateRunningGoldenSessionAsync();
        var connection = await ConnectAsync(intruder.AccessToken);

        var act = () => connection.InvokeAsync<KitchenSessionDto>("JoinSession", session.Id, KitchenStation.Pass);

        // Mismo error que una sesión inexistente: el hub no revela que la sesión existe (anti-BOLA).
        await act.Should().ThrowAsync<HubException>().Where(e => e.Message.Contains("resource-not-found"));
        var missing = () => connection.InvokeAsync<KitchenSessionDto>("JoinSession", Guid.NewGuid(),
            KitchenStation.Pass);
        await missing.Should().ThrowAsync<HubException>().Where(e => e.Message.Contains("resource-not-found"));
    }

    [Fact]
    public async Task Connect_WithoutToken_IsRejected()
    {
        var connection = Track(Factory.CreateHubConnection(accessToken: null));

        var act = () => connection.StartAsync();

        (await act.Should().ThrowAsync<HttpRequestException>())
            .Which.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        connection.State.Should().Be(HubConnectionState.Disconnected);
    }

    private HubConnection Track(HubConnection connection)
    {
        _connections.Add(connection);
        return connection;
    }

    private async Task<HubConnection> ConnectAsync(string accessToken)
    {
        var connection = Track(Factory.CreateHubConnection(accessToken));
        await connection.StartAsync();
        return connection;
    }

    private async Task<StationListener> JoinAsync(AuthenticatedClient chef, Guid sessionId, KitchenStation station)
    {
        var connection = Track(Factory.CreateHubConnection(chef.AccessToken));
        var listener = new StationListener();
        connection.On<StepCompletedEvent>(nameof(IKitchenPassClient.StepCompleted),
            e => listener.StepCompleted.TrySetResult(e));
        connection.On<DependencyResolvedEvent>(nameof(IKitchenPassClient.DependencyResolved),
            e => listener.DependencyResolved.TrySetResult(e));
        await connection.StartAsync();
        await connection.InvokeAsync<KitchenSessionDto>("JoinSession", sessionId, station);
        return listener;
    }

    public override async Task DisposeAsync()
    {
        foreach (var connection in _connections)
        {
            await connection.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    private sealed class StationListener
    {
        public TaskCompletionSource<StepCompletedEvent> StepCompleted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<DependencyResolvedEvent> DependencyResolved { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
