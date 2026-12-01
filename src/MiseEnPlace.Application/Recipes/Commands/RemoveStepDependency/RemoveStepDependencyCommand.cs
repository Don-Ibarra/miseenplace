using MediatR;

namespace MiseEnPlace.Application.Recipes.Commands.RemoveStepDependency;

public sealed record RemoveStepDependencyCommand(Guid RecipeId, Guid DependencyId) : IRequest<Unit>;
