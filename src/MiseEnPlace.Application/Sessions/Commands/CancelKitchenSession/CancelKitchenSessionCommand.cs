using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Commands.CancelKitchenSession;

public sealed record CancelKitchenSessionCommand(Guid SessionId) : IRequest<KitchenSessionDto>;
