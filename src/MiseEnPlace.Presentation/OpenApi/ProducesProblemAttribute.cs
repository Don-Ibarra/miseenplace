using Microsoft.AspNetCore.Mvc;
using MiseEnPlace.Presentation.ErrorHandling;

namespace MiseEnPlace.Presentation.OpenApi;

/// <summary>Documenta un status de error con cuerpo <c>application/problem+json</c>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ProducesProblemAttribute(int statusCode)
    : ProducesResponseTypeAttribute(typeof(ProblemDetails), statusCode, ProblemFactory.ProblemJsonContentType);

/// <summary>Documenta el 400 con <c>errors</c> (<see cref="ValidationProblemDetails"/>).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ProducesValidationProblemAttribute()
    : ProducesResponseTypeAttribute(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest,
        ProblemFactory.ProblemJsonContentType);
