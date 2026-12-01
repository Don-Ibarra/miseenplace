using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Queries.GetKitchenSession;

public sealed record GetKitchenSessionQuery(Guid SessionId) : IRequest<KitchenSessionDto>;
