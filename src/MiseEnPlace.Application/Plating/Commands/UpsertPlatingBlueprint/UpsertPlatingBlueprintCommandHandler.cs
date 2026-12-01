using MediatR;
using MiseEnPlace.Application.Abstractions;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Application.Recipes;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes;

namespace MiseEnPlace.Application.Plating.Commands.UpsertPlatingBlueprint;

public sealed class UpsertPlatingBlueprintCommandHandler(
    IRecipeRepository recipes, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<UpsertPlatingBlueprintCommand, PlatingBlueprintDto>
{
    public async Task<PlatingBlueprintDto> Handle(UpsertPlatingBlueprintCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await recipes.GetForOwnerAsync(request.RecipeId, currentUser.ChefId, asTracking: true,
                cancellationToken)
            ?? throw new NotFoundException(nameof(Recipe));
        var elements = request.Elements
            .Select(e => new PlatingElementDefinition(e.SourceStepId, e.Label, e.XMm, e.YMm, e.Layer, e.WeightGrams,
                e.FootprintMm, e.Shape, e.RotationDegrees, e.Tool))
            .ToList();
        var blueprint = recipe.UpsertBlueprint(request.PlateShape, request.PlateDiameterMm, request.Notes, elements,
            timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return blueprint.ToDto(recipe.StepCodesById());
    }
}
