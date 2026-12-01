using MediatR;
using Microsoft.Extensions.Logging;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Commands.StartKitchenSession;

public sealed class StartKitchenSessionCommandHandler(
    IKitchenSessionRepository sessions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IKitchenPassNotifier notifier,
    TimeProvider timeProvider,
    ILogger<StartKitchenSessionCommandHandler> logger)
    : IRequestHandler<StartKitchenSessionCommand, KitchenSessionDto>
{
    public async Task<KitchenSessionDto> Handle(StartKitchenSessionCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(KitchenSession));
        var now = timeProvider.GetUtcNow();
        session.Start(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var started = new SessionStartedEvent(session.Id, session.RecipeId, session.RecipeName, now,
            session.PlanStartUtc, session.TargetServeTimeUtc);
        await SafeNotification.SendAsync(logger, nameof(SessionStartedEvent), session.Id,
            () => notifier.SessionStartedAsync(started, cancellationToken));

        return session.ToDto();
    }
}
