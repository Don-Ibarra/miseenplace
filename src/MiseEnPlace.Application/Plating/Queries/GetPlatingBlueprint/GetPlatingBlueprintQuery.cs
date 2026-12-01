using MediatR;
using MiseEnPlace.Application.Plating.Dtos;

namespace MiseEnPlace.Application.Plating.Queries.GetPlatingBlueprint;

public sealed record GetPlatingBlueprintQuery(Guid RecipeId) : IRequest<PlatingBlueprintDto>;
