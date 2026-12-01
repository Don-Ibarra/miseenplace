using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Queries.GetKitchenSessionSnapshot;

public sealed class GetKitchenSessionSnapshotQueryHandler(IKitchenSessionRepository sessions)
    : IRequestHandler<GetKitchenSessionSnapshotQuery, KitchenSessionDto?>
{
    public async Task<KitchenSessionDto?> Handle(GetKitchenSessionSnapshotQuery request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, request.ChefId, asTracking: false,
            cancellationToken);
        return session?.ToDto();
    }
}
