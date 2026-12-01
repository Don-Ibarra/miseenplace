using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Commands.DeleteRecipe;

public sealed class DeleteRecipeCommandHandler(
    IRecipeRepository recipes, IKitchenSessionRepository sessions, IUnitOfWork unitOfWork, ICurrentUser currentUser)
    : IRequestHandler<DeleteRecipeCommand, Unit>
{
    public async Task<Unit> Handle(DeleteRecipeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var chefId = currentUser.ChefId;
        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, chefId, asTracking: true, cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));

        // Las sesiones guardan una copia del plan, pero borrar la receta en pleno servicio confunde a la cocina.
        var activeSessionIds = await sessions.ListActiveIdsForRecipeAsync(recipe.Id, chefId, cancellationToken);
        if (activeSessionIds.Count > 0)
        {
            throw new RecipeHasActiveSessionsException(recipe.Id, activeSessionIds);
        }

        recipes.Remove(recipe);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
