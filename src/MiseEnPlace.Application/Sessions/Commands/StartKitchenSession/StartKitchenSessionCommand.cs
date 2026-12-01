using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Commands.StartKitchenSession;

public sealed record StartKitchenSessionCommand(Guid SessionId) : IRequest<KitchenSessionDto>;
