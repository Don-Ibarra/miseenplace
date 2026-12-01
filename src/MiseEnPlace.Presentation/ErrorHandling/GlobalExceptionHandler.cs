using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Presentation.ErrorHandling;

/// <summary>Traduce toda excepción a ProblemDetails (RFC 9457) según SPEC §7.4.</summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        // El cliente se desconectó: no hay a quién responderle.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return true;
        }

        var problem = ToProblem(exception);
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private ProblemDetails ToProblem(Exception exception)
    {
        switch (exception)
        {
            case ValidationException validation:
                return ProblemFactory.Validation(validation.Errors.Select(e => (e.PropertyName, e.ErrorMessage)));
            case BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }:
                return ProblemFactory.Create(StatusCodes.Status413PayloadTooLarge, ProblemTypes.PayloadTooLarge,
                    "El cuerpo del request supera los 256 KB.");
            case BadHttpRequestException:
                return ProblemFactory.Validation([(string.Empty, "El request está mal formado.")]);
        }

        if (ExceptionProblemMap.Find(exception) is { } mapping)
        {
            // En el dominio manda el Code de la excepción; el mapa aporta el status.
            var code = exception is DomainException domain ? domain.Code : mapping.Code;
            return ProblemFactory.Create(mapping.Status, code, exception.Message,
                ExceptionProblemMap.ExtensionsFor(exception));
        }

        LogUnhandled(logger, exception);
        return ProblemFactory.Create(StatusCodes.Status500InternalServerError, ProblemTypes.InternalError,
            "Ocurrió un error inesperado. Usá el traceId para rastrearlo en los logs.");
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Excepción no controlada")]
    private static partial void LogUnhandled(ILogger logger, Exception exception);
}
