using MediatR;
using Microsoft.AspNetCore.Mvc;
using MiseEnPlace.Application.Sessions.Commands.CancelKitchenSession;
using MiseEnPlace.Application.Sessions.Commands.CompleteSessionStep;
using MiseEnPlace.Application.Sessions.Commands.CreateKitchenSession;
using MiseEnPlace.Application.Sessions.Commands.StartKitchenSession;
using MiseEnPlace.Application.Sessions.Commands.StartSessionStep;
using MiseEnPlace.Application.Sessions.Dtos;
using MiseEnPlace.Application.Sessions.Queries.GetKitchenSession;
using MiseEnPlace.Presentation.Contracts;
using MiseEnPlace.Presentation.OpenApi;

namespace MiseEnPlace.Presentation.Controllers;

/// <remarks><c>{stepId}</c> es el Id del <c>CookingStep</c> original (<c>ScheduledStepDto.StepId</c>).</remarks>
[ApiController]
[Route("api/v1/kitchen-sessions")]
[ProducesProblem(StatusCodes.Status401Unauthorized)]
[ProducesProblem(StatusCodes.Status429TooManyRequests)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public sealed class KitchenSessionsController(ISender sender) : ControllerBase
{
    /// <summary>Crea una sesión de pase con el plan congelado para el horario de despacho.</summary>
    [HttpPost]
    [ProducesResponseType<KitchenSessionDto>(StatusCodes.Status201Created)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<KitchenSessionDto>> Create(CreateKitchenSessionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await sender.Send(
            new CreateKitchenSessionCommand(request.RecipeId, request.TargetServeTimeUtc.ToUniversalTime()),
            cancellationToken);
        return CreatedAtAction(nameof(GetById), new { sessionId = session.Id }, session);
    }

    /// <summary>Estado actual de la sesión.</summary>
    [HttpGet("{sessionId:guid}")]
    [ProducesResponseType<KitchenSessionDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<KitchenSessionDto>> GetById(Guid sessionId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetKitchenSessionQuery(sessionId), cancellationToken));

    /// <summary>Arranca el servicio: desde acá corren las alertas del Modo Pase.</summary>
    [HttpPost("{sessionId:guid}/start")]
    [ProducesResponseType<KitchenSessionDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<KitchenSessionDto>> Start(Guid sessionId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new StartKitchenSessionCommand(sessionId), cancellationToken));

    /// <summary>Marca un paso como iniciado.</summary>
    [HttpPost("{sessionId:guid}/steps/{stepId:guid}/start")]
    [ProducesResponseType<ScheduledStepDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ScheduledStepDto>> StartStep(Guid sessionId, Guid stepId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new StartSessionStepCommand(sessionId, stepId), cancellationToken));

    /// <summary>Marca un paso como terminado y libera a sus sucesores.</summary>
    [HttpPost("{sessionId:guid}/steps/{stepId:guid}/complete")]
    [ProducesResponseType<ScheduledStepDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ScheduledStepDto>> CompleteStep(Guid sessionId, Guid stepId,
        CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CompleteSessionStepCommand(sessionId, stepId), cancellationToken));

    /// <summary>Cancela la sesión.</summary>
    [HttpPost("{sessionId:guid}/cancel")]
    [ProducesResponseType<KitchenSessionDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<KitchenSessionDto>> Cancel(Guid sessionId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CancelKitchenSessionCommand(sessionId), cancellationToken));
}
