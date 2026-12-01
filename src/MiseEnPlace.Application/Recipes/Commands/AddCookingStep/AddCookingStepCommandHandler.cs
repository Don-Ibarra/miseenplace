using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Recipes.Commands.AddCookingStep;

public sealed class AddCookingStepCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<AddCookingStepCommand, CookingStepDto>
{
    public async Task<CookingStepDto> Handle(AddCookingStepCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        var step = recipe.AddStep(
            new CookingStepDefinition(request.Code, request.Name, request.Station, request.DurationSeconds,
                request.HoldingWindowSeconds, request.TargetTemperatureCelsius, request.Instructions),
            timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return step.ToDto();
    }
}
