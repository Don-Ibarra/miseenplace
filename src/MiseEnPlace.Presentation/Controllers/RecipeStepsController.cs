using MediatR;
using Microsoft.AspNetCore.Mvc;
using MiseEnPlace.Application.Recipes.Commands.AddCookingStep;
using MiseEnPlace.Application.Recipes.Commands.RemoveCookingStep;
using MiseEnPlace.Application.Recipes.Commands.UpdateCookingStep;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Presentation.Contracts;
using MiseEnPlace.Presentation.OpenApi;

namespace MiseEnPlace.Presentation.Controllers;

[ApiController]
[Route("api/v1/recipes/{recipeId:guid}/steps")]
[ProducesProblem(StatusCodes.Status401Unauthorized)]
[ProducesProblem(StatusCodes.Status429TooManyRequests)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public sealed class RecipeStepsController(ISender sender) : ControllerBase
{
    /// <summary>Agrega un paso a la receta.</summary>
    [HttpPost]
    [ProducesResponseType<CookingStepDto>(StatusCodes.Status201Created)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<CookingStepDto>> Add(Guid recipeId, CookingStepRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var step = await sender.Send(new AddCookingStepCommand(recipeId, request.Code, request.Name, request.Station,
            request.DurationSeconds, request.HoldingWindowSeconds, request.TargetTemperatureCelsius,
            request.Instructions), cancellationToken);
        return CreatedAtAction(nameof(RecipesController.GetById), "Recipes", new { recipeId }, step);
    }

    /// <summary>Modifica un paso de la receta.</summary>
    [HttpPut("{stepId:guid}")]
    [ProducesResponseType<CookingStepDto>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CookingStepDto>> Update(Guid recipeId, Guid stepId, CookingStepRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Ok(await sender.Send(new UpdateCookingStepCommand(recipeId, stepId, request.Code, request.Name,
            request.Station, request.DurationSeconds, request.HoldingWindowSeconds, request.TargetTemperatureCelsius,
            request.Instructions), cancellationToken));
    }

    /// <summary>Quita el paso y sus dependencias.</summary>
    [HttpDelete("{stepId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remove(Guid recipeId, Guid stepId, CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveCookingStepCommand(recipeId, stepId), cancellationToken);
        return NoContent();
    }
}
