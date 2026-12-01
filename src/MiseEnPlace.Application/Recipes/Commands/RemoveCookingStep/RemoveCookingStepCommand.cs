using MediatR;

namespace MiseEnPlace.Application.Recipes.Commands.RemoveCookingStep;

public sealed record RemoveCookingStepCommand(Guid RecipeId, Guid StepId) : IRequest<Unit>;
