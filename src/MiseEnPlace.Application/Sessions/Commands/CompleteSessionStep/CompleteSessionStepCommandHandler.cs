using MediatR;
using Microsoft.Extensions.Logging;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Commands.CompleteSessionStep;

public sealed class CompleteSessionStepCommandHandler(
    IKitchenSessionRepository sessions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IKitchenPassNotifier notifier,
    TimeProvider timeProvider,
    ILogger<CompleteSessionStepCommandHandler> logger)
    : IRequestHandler<CompleteSessionStepCommand, ScheduledStepDto>
{
    public async Task<ScheduledStepDto> Handle(CompleteSessionStepCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(KitchenSession));

        StepCompletionResult result;
        try
        {
            result = session.CompleteStep(request.StepId, timeProvider.GetUtcNow());
        }
        catch (UnknownStepReferenceException e) when (e.StepId == request.StepId)
        {
            throw new NotFoundException(nameof(CookingStep));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await NotifyAsync(session, result, cancellationToken);
        return session.ToStepDto(result.Step);
    }

    private async Task NotifyAsync(KitchenSession session, StepCompletionResult result, CancellationToken ct)
    {
        var step = result.Step;
        var completed = new StepCompletedEvent(session.Id, step.StepId, step.Code, step.Station,
            step.ActualEndUtc!.Value, [.. result.UnblockedSteps.Select(s => s.Code)]);
        await SafeNotification.SendAsync(logger, nameof(StepCompletedEvent), session.Id,
            () => notifier.StepCompletedAsync(completed, ct));

        foreach (var unblocked in result.UnblockedSteps)
        {
            var resolved = new DependencyResolvedEvent(session.Id, unblocked.StepId, unblocked.Code,
                unblocked.Station, step.Code, unblocked.PlannedStartUtc);
            await SafeNotification.SendAsync(logger, nameof(DependencyResolvedEvent), session.Id,
                () => notifier.DependencyResolvedAsync(resolved, ct));
        }

        if (result.SessionCompleted)
        {
            var sessionCompleted = new SessionCompletedEvent(session.Id, session.CompletedAtUtc!.Value,
                session.TargetServeTimeUtc, result.ServeDeviationSeconds!.Value);
            await SafeNotification.SendAsync(logger, nameof(SessionCompletedEvent), session.Id,
                () => notifier.SessionCompletedAsync(sessionCompleted, ct));
        }
    }
}
