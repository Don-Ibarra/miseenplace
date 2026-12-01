using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Sessions.Events;

namespace MiseEnPlace.UnitTests.Fakes;

/// <summary>Guarda los eventos en orden de emisión; con <see cref="ThrowOnNotify"/> simula un canal caído.</summary>
public sealed class RecordingKitchenPassNotifier : IKitchenPassNotifier
{
    private readonly List<object> _events = [];

    public IReadOnlyList<object> Events => _events;

    public Exception? ThrowOnNotify { get; set; }

    public Task SessionStartedAsync(SessionStartedEvent e, CancellationToken ct) => Record(e);

    public Task StepUpcomingAsync(StepUpcomingEvent e, CancellationToken ct) => Record(e);

    public Task StepDueAsync(StepDueEvent e, CancellationToken ct) => Record(e);

    public Task StepStartedAsync(StepStartedEvent e, CancellationToken ct) => Record(e);

    public Task StepCompletedAsync(StepCompletedEvent e, CancellationToken ct) => Record(e);

    public Task DependencyResolvedAsync(DependencyResolvedEvent e, CancellationToken ct) => Record(e);

    public Task CriticalStepDelayedAsync(CriticalStepDelayedEvent e, CancellationToken ct) => Record(e);

    public Task HoldingWindowExceededAsync(HoldingWindowExceededEvent e, CancellationToken ct) => Record(e);

    public Task SessionCompletedAsync(SessionCompletedEvent e, CancellationToken ct) => Record(e);

    public Task SessionCancelledAsync(SessionCancelledEvent e, CancellationToken ct) => Record(e);

    private Task Record(object e)
    {
        if (ThrowOnNotify is not null)
        {
            return Task.FromException(ThrowOnNotify);
        }

        _events.Add(e);
        return Task.CompletedTask;
    }
}
