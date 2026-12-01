using MediatR;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Queries.GetRecipeSchedule;

public sealed record GetRecipeScheduleQuery(Guid RecipeId, DateTimeOffset TargetServeTimeUtc) : IRequest<ScheduleDto>;
