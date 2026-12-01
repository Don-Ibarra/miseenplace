using MediatR;
using MiseEnPlace.Application.Recipes.Dtos;

namespace MiseEnPlace.Application.Recipes.Commands.AddStepDependency;

public sealed record AddStepDependencyCommand(Guid RecipeId, Guid PredecessorStepId, Guid SuccessorStepId)
    : IRequest<StepDependencyDto>;
