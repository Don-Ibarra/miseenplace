using MediatR;
using Microsoft.AspNetCore.Mvc;
using MiseEnPlace.Application.Recipes.Commands.AddStepDependency;
using MiseEnPlace.Application.Recipes.Commands.RemoveStepDependency;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Presentation.Contracts;
using MiseEnPlace.Presentation.OpenApi;

namespace MiseEnPlace.Presentation.Controllers;

[ApiController]
[Route("api/v1/recipes/{recipeId:guid}/dependencies")]
[ProducesProblem(StatusCodes.Status401Unauthorized)]
[ProducesProblem(StatusCodes.Status429TooManyRequests)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public sealed class RecipeDependenciesController(ISender sender) : ControllerBase
{
    /// <summary>Agrega la arista predecesor → sucesor; rechaza ciclos.</summary>
    [HttpPost]
    [ProducesResponseType<StepDependencyDto>(StatusCodes.Status201Created)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<StepDependencyDto>> Add(Guid recipeId, StepDependencyRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dependency = await sender.Send(
            new AddStepDependencyCommand(recipeId, request.PredecessorStepId, request.SuccessorStepId),
            cancellationToken);
        return CreatedAtAction(nameof(RecipesController.GetById), "Recipes", new { recipeId }, dependency);
    }

    /// <summary>Quita una dependencia.</summary>
    [HttpDelete("{dependencyId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid recipeId, Guid dependencyId, CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveStepDependencyCommand(recipeId, dependencyId), cancellationToken);
        return NoContent();
    }
}
