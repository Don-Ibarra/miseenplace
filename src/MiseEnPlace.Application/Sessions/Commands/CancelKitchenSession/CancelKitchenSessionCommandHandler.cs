using MediatR;
using Microsoft.Extensions.Logging;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Events;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Commands.CancelKitchenSession;

public sealed class CancelKitchenSessionCommandHandler(
    IKitchenSessionRepository sessions,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IKitchenPassNotifier notifier,
    TimeProvider timeProvider,
    ILogger<CancelKitchenSessionCommandHandler> logger)
    : IRequestHandler<CancelKitchenSessionCommand, KitchenSessionDto>
{
    public async Task<KitchenSessionDto> Handle(CancelKitchenSessionCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(KitchenSession));
        var now = timeProvider.GetUtcNow();
        session.Cancel(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var cancelled = new SessionCancelledEvent(session.Id, now);
        await SafeNotification.SendAsync(logger, nameof(SessionCancelledEvent), session.Id,
            () => notifier.SessionCancelledAsync(cancelled, cancellationToken));

        return session.ToDto();
    }
}
