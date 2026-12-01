using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Recipes;
using MiseEnPlace.Domain.Recipes.Exceptions;

namespace MiseEnPlace.Application.Recipes.Commands.UpdateCookingStep;

public sealed class UpdateCookingStepCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<UpdateCookingStepCommand, CookingStepDto>
{
    public async Task<CookingStepDto> Handle(UpdateCookingStepCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        var definition = new CookingStepDefinition(request.Code, request.Name, request.Station,
            request.DurationSeconds, request.HoldingWindowSeconds, request.TargetTemperatureCelsius,
            request.Instructions);

        CookingStep step;
        try
        {
            step = recipe.UpdateStep(request.StepId, definition, timeProvider.GetUtcNow());
        }
        catch (UnknownStepReferenceException e) when (e.StepId == request.StepId)
        {
            // El paso viene en la ruta: si no existe es un 404, no un 422.
            throw new NotFoundException(nameof(CookingStep));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return step.ToDto();
    }
}
