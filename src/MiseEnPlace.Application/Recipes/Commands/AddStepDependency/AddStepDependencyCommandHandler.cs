using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Commands.AddStepDependency;

/// <remarks>
/// Los pasos vienen en el body, no en la ruta: un paso ajeno a la receta queda como
/// <c>unknown-step-reference</c> (422).
/// </remarks>
public sealed class AddStepDependencyCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<AddStepDependencyCommand, StepDependencyDto>
{
    public async Task<StepDependencyDto> Handle(AddStepDependencyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        var dependency = recipe.AddDependency(request.PredecessorStepId, request.SuccessorStepId,
            timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return dependency.ToDto(recipe.StepCodesById());
    }
}
