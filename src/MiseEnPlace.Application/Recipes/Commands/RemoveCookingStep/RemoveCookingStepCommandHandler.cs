using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;

namespace MiseEnPlace.Application.Recipes.Commands.RemoveCookingStep;

public sealed class RemoveCookingStepCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RemoveCookingStepCommand, Unit>
{
    public async Task<Unit> Handle(RemoveCookingStepCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        try
        {
            recipe.RemoveStep(request.StepId, timeProvider.GetUtcNow());
        }
        catch (UnknownStepReferenceException e) when (e.StepId == request.StepId)
        {
            throw new NotFoundException(nameof(CookingStep));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
