using System.Collections.Frozen;
using FluentValidation;
using MiseEnPlace.Application.Common.Exceptions;
using MiseEnPlace.Application.Recipes.Dtos;
using MiseEnPlace.Domain.Common;
using MiseEnPlace.Domain.Plating;
using MiseEnPlace.Domain.Recipes.Exceptions;
using MiseEnPlace.Domain.Scheduling.Exceptions;
using MiseEnPlace.Domain.Sessions.Exceptions;

namespace MiseEnPlace.Presentation.ErrorHandling;

public sealed record ProblemMapping(int Status, string Code);

/// <summary>
/// Tabla explícita excepción → status y código (SPEC §2.8 y §7.4). Cada excepción de dominio nueva necesita su fila:
/// <c>ProblemDetailsMappingTests</c> lo verifica por reflexión.
/// </summary>
public static class ExceptionProblemMap
{
    public static FrozenDictionary<Type, ProblemMapping> Mappings { get; } = new Dictionary<Type, ProblemMapping>
    {
        [typeof(DomainValidationException)] = new(StatusCodes.Status422UnprocessableEntity, "domain-validation"),
        [typeof(DuplicateStepCodeException)] = new(StatusCodes.Status409Conflict, "duplicate-step-code"),
        [typeof(UnknownStepReferenceException)] =
            new(StatusCodes.Status422UnprocessableEntity, "unknown-step-reference"),
        [typeof(SelfDependencyException)] = new(StatusCodes.Status422UnprocessableEntity, "self-dependency"),
        [typeof(DuplicateDependencyException)] = new(StatusCodes.Status409Conflict, "duplicate-dependency"),
        [typeof(DependencyCycleException)] = new(StatusCodes.Status422UnprocessableEntity, "dependency-cycle"),
        [typeof(RecipeLimitExceededException)] =
            new(StatusCodes.Status422UnprocessableEntity, "recipe-limit-exceeded"),
        [typeof(StepReferencedByPlatingElementException)] =
            new(StatusCodes.Status409Conflict, "step-referenced-by-plating"),
        [typeof(ElementOutsidePlateException)] =
            new(StatusCodes.Status422UnprocessableEntity, "element-outside-plate"),
        [typeof(EmptyRecipeGraphException)] = new(StatusCodes.Status422UnprocessableEntity, "empty-recipe-graph"),
        [typeof(ThermalWindowViolationException)] =
            new(StatusCodes.Status422UnprocessableEntity, "thermal-window-violation"),
        [typeof(TargetServeTimeTooSoonException)] =
            new(StatusCodes.Status422UnprocessableEntity, "target-serve-time-too-soon"),
        [typeof(InvalidSessionStateException)] = new(StatusCodes.Status409Conflict, "invalid-session-state"),
        [typeof(InvalidStepStateException)] = new(StatusCodes.Status409Conflict, "invalid-step-state"),
        [typeof(StepNotReadyException)] = new(StatusCodes.Status409Conflict, "step-not-ready"),
        [typeof(NotFoundException)] = new(StatusCodes.Status404NotFound, NotFoundException.Code),
        [typeof(RecipeHasActiveSessionsException)] =
            new(StatusCodes.Status409Conflict, RecipeHasActiveSessionsException.Code),
        [typeof(ConcurrencyConflictException)] =
            new(StatusCodes.Status409Conflict, ConcurrencyConflictException.Code),
        [typeof(ValidationException)] = new(StatusCodes.Status400BadRequest, ProblemTypes.ValidationFailed),
        [typeof(UnauthorizedAccessException)] = new(StatusCodes.Status401Unauthorized, ProblemTypes.Unauthorized),
    }.ToFrozenDictionary();

    public static ProblemMapping? Find(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Mappings.GetValueOrDefault(exception.GetType());
    }

    /// <summary>Extensiones de negocio de SPEC §2.8, sin <c>traceId</c> (se agrega al escribir la respuesta).</summary>
    public static IReadOnlyDictionary<string, object?> ExtensionsFor(Exception exception) => exception switch
    {
        // Las violaciones viajan como ThermalViolationDto, igual que en ScheduleDto: sin los Id internos.
        ThermalWindowViolationException thermal => new Dictionary<string, object?>
        {
            ["violations"] = thermal.Violations
                .Select(v => new ThermalViolationDto(v.StepCode, v.ConsumerStepCode, v.WaitSeconds,
                    v.HoldingWindowSeconds, v.ExcessSeconds))
                .ToList(),
        },
        DomainException domain => domain.Extensions,
        NotFoundException notFound => new Dictionary<string, object?> { ["resource"] = notFound.ResourceName },
        RecipeHasActiveSessionsException active =>
            new Dictionary<string, object?> { ["activeSessionIds"] = active.ActiveSessionIds },
        _ => new Dictionary<string, object?>(),
    };
}
