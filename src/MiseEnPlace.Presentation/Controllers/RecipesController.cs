using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using MiseEnPlace.Application.Common.Paging;
using MiseEnPlace.Application.Recipes.Commands.CreateRecipe;
using MiseEnPlace.Application.Recipes.Commands.DeleteRecipe;
using MiseEnPlace.Application.Recipes.Commands.UpdateRecipe;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Application.Recipes.Queries.GetRecipeById;
using MiseEnPlace.Application.Recipes.Queries.GetRecipeSchedule;
using MiseEnPlace.Application.Recipes.Queries.ListRecipes;
using MiseEnPlace.Presentation.Contracts;
using MiseEnPlace.Presentation.OpenApi;

namespace MiseEnPlace.Presentation.Controllers;

[ApiController]
[Route("api/v1/recipes")]
[ProducesProblem(StatusCodes.Status401Unauthorized)]
[ProducesProblem(StatusCodes.Status429TooManyRequests)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public sealed class RecipesController(ISender sender) : ControllerBase
{
    /// <summary>Lista paginada de las recetas del chef.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RecipeSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    public async Task<ActionResult<PagedResult<RecipeSummaryDto>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await sender.Send(new ListRecipesQuery(page, pageSize), cancellationToken));

    /// <summary>Crea una receta vacía.</summary>
    [HttpPost]
    [ProducesResponseType<RecipeDetailDto>(StatusCodes.Status201Created)]
    [ProducesValidationProblem]
    public async Task<ActionResult<RecipeDetailDto>> Create(RecipeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var recipe = await sender.Send(
            new CreateRecipeCommand(request.Name, request.Description, request.Servings), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { recipeId = recipe.Id }, recipe);
    }

    /// <summary>Detalle de la receta con sus pasos y dependencias.</summary>
    [HttpGet("{recipeId:guid}")]
    [ProducesResponseType<RecipeDetailDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecipeDetailDto>> GetById(Guid recipeId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetRecipeByIdQuery(recipeId), cancellationToken));

    /// <summary>Modifica nombre, descripción y porciones.</summary>
    [HttpPut("{recipeId:guid}")]
    [ProducesResponseType<RecipeDetailDto>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecipeDetailDto>> Update(Guid recipeId, RecipeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Ok(await sender.Send(
            new UpdateRecipeCommand(recipeId, request.Name, request.Description, request.Servings),
            cancellationToken));
    }

    /// <summary>Borra la receta si no tiene sesiones de pase activas.</summary>
    [HttpDelete("{recipeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid recipeId, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteRecipeCommand(recipeId), cancellationToken);
        return NoContent();
    }

    /// <summary>Plan de producción hacia atrás desde el horario de despacho (ruta crítica).</summary>
    [HttpGet("{recipeId:guid}/schedule")]
    [ProducesResponseType<ScheduleDto>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ScheduleDto>> GetSchedule(Guid recipeId,
        [FromQuery, BindRequired] DateTimeOffset targetServeTimeUtc, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetRecipeScheduleQuery(recipeId, targetServeTimeUtc.ToUniversalTime()),
            cancellationToken));
}
