using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;

namespace MiseEnPlace.Application.Recipes.Commands.RemoveStepDependency;

public sealed class RemoveStepDependencyCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RemoveStepDependencyCommand, Unit>
{
    public async Task<Unit> Handle(RemoveStepDependencyCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        try
        {
            recipe.RemoveDependency(request.DependencyId, timeProvider.GetUtcNow());
        }
        catch (UnknownStepReferenceException e) when (e.StepId == request.DependencyId)
        {
            // SPEC §7.4: el Id de la ruta inexistente se informa como 404 de "CookingStep".
            throw new NotFoundException(nameof(CookingStep));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
