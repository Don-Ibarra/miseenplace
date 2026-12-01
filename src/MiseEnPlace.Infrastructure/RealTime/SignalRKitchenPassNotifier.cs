using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Infrastructure.RealTime;

/// <summary>
/// Genérico sobre el hub para no referenciar Presentation (ADR-001): Presentation lo registra con
/// <c>KitchenPassHub</c>. Ruteo de grupos según SPEC §7.5.
/// </summary>
public sealed partial class SignalRKitchenPassNotifier<THub>(
    IHubContext<THub, IKitchenPassClient> hub,
    ILogger<SignalRKitchenPassNotifier<THub>> logger)
    : IKitchenPassNotifier
    where THub : Hub<IKitchenPassClient>
{
    public Task SessionStartedAsync(SessionStartedEvent e, CancellationToken ct) =>
        ToSession(nameof(IKitchenPassClient.SessionStarted), e.SessionId, c => c.SessionStarted(e), ct);

    public Task StepUpcomingAsync(StepUpcomingEvent e, CancellationToken ct) =>
        ToStation(nameof(IKitchenPassClient.StepUpcoming), e.SessionId, e.Station, c => c.StepUpcoming(e), ct);

    public Task StepDueAsync(StepDueEvent e, CancellationToken ct) =>
        ToStation(nameof(IKitchenPassClient.StepDue), e.SessionId, e.Station, c => c.StepDue(e), ct);

    public Task StepStartedAsync(StepStartedEvent e, CancellationToken ct) =>
        ToStation(nameof(IKitchenPassClient.StepStarted), e.SessionId, e.Station, c => c.StepStarted(e), ct);

    public Task StepCompletedAsync(StepCompletedEvent e, CancellationToken ct) =>
        ToSession(nameof(IKitchenPassClient.StepCompleted), e.SessionId, c => c.StepCompleted(e), ct);

    // e.Station es la del sucesor que quedó listo.
    public Task DependencyResolvedAsync(DependencyResolvedEvent e, CancellationToken ct) =>
        ToStation(nameof(IKitchenPassClient.DependencyResolved), e.SessionId, e.Station,
            c => c.DependencyResolved(e), ct);

    public Task CriticalStepDelayedAsync(CriticalStepDelayedEvent e, CancellationToken ct) =>
        ToSession(nameof(IKitchenPassClient.CriticalStepDelayed), e.SessionId, c => c.CriticalStepDelayed(e), ct);

    // e.Station es la del productor cuya salida se está pasando.
    public Task HoldingWindowExceededAsync(HoldingWindowExceededEvent e, CancellationToken ct) =>
        ToStation(nameof(IKitchenPassClient.HoldingWindowExceeded), e.SessionId, e.Station,
            c => c.HoldingWindowExceeded(e), ct);

    public Task SessionCompletedAsync(SessionCompletedEvent e, CancellationToken ct) =>
        ToSession(nameof(IKitchenPassClient.SessionCompleted), e.SessionId, c => c.SessionCompleted(e), ct);

    public Task SessionCancelledAsync(SessionCancelledEvent e, CancellationToken ct) =>
        ToSession(nameof(IKitchenPassClient.SessionCancelled), e.SessionId, c => c.SessionCancelled(e), ct);

    private Task ToSession(string eventName, Guid sessionId, Func<IKitchenPassClient, Task> send,
        CancellationToken ct) =>
        SendAsync(eventName, sessionId, [KitchenPassGroups.Session(sessionId)], send, ct);

    private Task ToStation(string eventName, Guid sessionId, KitchenStation station,
        Func<IKitchenPassClient, Task> send, CancellationToken ct) =>
        SendAsync(eventName, sessionId, KitchenPassGroups.StationAndPass(sessionId, station), send, ct);

    private async Task SendAsync(string eventName, Guid sessionId, IReadOnlyList<string> groups,
        Func<IKitchenPassClient, Task> send, CancellationToken ct)
    {
        // El proxy tipado de SignalR no recibe CancellationToken: se corta antes de enviar.
        ct.ThrowIfCancellationRequested();
        await send(hub.Clients.Groups(groups));
        LogSent(logger, eventName, sessionId, groups.Count);
    }

    [LoggerMessage(Level = LogLevel.Debug,
        Message = "Evento {EventName} de la sesión {SessionId} enviado a {GroupCount} grupo(s)")]
    private static partial void LogSent(ILogger logger, string eventName, Guid sessionId, int groupCount);
}
