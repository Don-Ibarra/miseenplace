using MediatR;
using MiseEnPlace.Application.Abstractions;

namespace MiseEnPlace.Application.Sessions.Queries.CanAccessKitchenSession;

public sealed class CanAccessKitchenSessionQueryHandler(IKitchenSessionRepository sessions)
    : IRequestHandler<CanAccessKitchenSessionQuery, bool>
{
    public async Task<bool> Handle(CanAccessKitchenSessionQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, request.ChefId, asTracking: false,
            cancellationToken);
        return session is not null;
    }
}
