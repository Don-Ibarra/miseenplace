using MediatR;
using Microsoft.Extensions.Logging;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Commands.StartSessionStep;

public sealed class StartSessionStepCommandHandler(
    IKitchenSessionRepository sessions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IKitchenPassNotifier notifier,
    TimeProvider timeProvider,
    ILogger<StartSessionStepCommandHandler> logger)
    : IRequestHandler<StartSessionStepCommand, ScheduledStepDto>
{
    public async Task<ScheduledStepDto> Handle(StartSessionStepCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(KitchenSession));

        StepStartResult result;
        try
        {
            result = session.StartStep(request.StepId, timeProvider.GetUtcNow());
        }
        catch (UnknownStepReferenceException e) when (e.StepId == request.StepId)
        {
            throw new NotFoundException(nameof(CookingStep));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var step = result.Step;
        var started = new StepStartedEvent(session.Id, step.StepId, step.Code, step.Station, step.ActualStartUtc!.Value,
            result.DeviationSeconds);
        await SafeNotification.SendAsync(logger, nameof(StepStartedEvent), session.Id,
            () => notifier.StepStartedAsync(started, cancellationToken));

        return session.ToStepDto(step);
    }
}
