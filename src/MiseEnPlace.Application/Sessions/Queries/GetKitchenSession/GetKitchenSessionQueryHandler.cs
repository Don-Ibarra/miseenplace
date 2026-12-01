using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Domain.Sessions;

namespace MiseEnPlace.Application.Sessions.Queries.GetKitchenSession;

public sealed class GetKitchenSessionQueryHandler(IKitchenSessionRepository sessions, ICurrentUser currentUser)
    : IRequestHandler<GetKitchenSessionQuery, KitchenSessionDto>
{
    public async Task<KitchenSessionDto> Handle(GetKitchenSessionQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sessions.GetForOwnerAsync(request.SessionId, currentUser.ChefId, asTracking: false,
                cancellationToken)
            ?? throw new NotFoundException(nameof(KitchenSession));
        return session.ToDto();
    }
}
