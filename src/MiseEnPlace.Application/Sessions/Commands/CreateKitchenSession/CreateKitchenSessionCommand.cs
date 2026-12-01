using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Commands.CreateKitchenSession;

public sealed record CreateKitchenSessionCommand(Guid RecipeId, DateTimeOffset TargetServeTimeUtc)
    : IRequest<KitchenSessionDto>;
