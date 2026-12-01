using MediatR;
using Microsoft.AspNetCore.Mvc;
using MiseEnPlace.Application.Plating.Commands.UpsertPlatingBlueprint;
using MiseEnPlace.Application.Plating.Dtos;
using MiseEnPlace.Application.Plating.Queries.GetPlatingBlueprint;
using MiseEnPlace.Presentation.Contracts;
using MiseEnPlace.Presentation.OpenApi;

namespace MiseEnPlace.Presentation.Controllers;

[ApiController]
[Route("api/v1/recipes/{recipeId:guid}/blueprint")]
[ProducesProblem(StatusCodes.Status401Unauthorized)]
[ProducesProblem(StatusCodes.Status429TooManyRequests)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public sealed class PlatingBlueprintsController(ISender sender) : ControllerBase
{
    /// <summary>Plano de emplatado de la receta.</summary>
    [HttpGet]
    [ProducesResponseType<PlatingBlueprintDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlatingBlueprintDto>> Get(Guid recipeId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetPlatingBlueprintQuery(recipeId), cancellationToken));

    /// <summary>Crea o reemplaza el plano de emplatado completo.</summary>
    [HttpPut]
    [ProducesResponseType<PlatingBlueprintDto>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PlatingBlueprintDto>> Upsert(Guid recipeId, PlatingBlueprintRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var elements = (request.Elements ?? [])
            .Select(e => new PlatingElementInput(e.SourceStepId, e.Label, e.XMm, e.YMm, e.Layer, e.WeightGrams,
                e.FootprintMm, e.Shape, e.RotationDegrees, e.Tool))
            .ToList();
        return Ok(await sender.Send(
            new UpsertPlatingBlueprintCommand(recipeId, request.PlateShape, request.PlateDiameterMm, request.Notes,
                elements),
            cancellationToken));
    }
}
