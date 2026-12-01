using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MiseEnPlace.Presentation.ErrorHandling;

/// <summary>Errores de binding de MVC (JSON inválido, propiedad desconocida) con el mismo formato que FluentValidation.</summary>
internal static class InvalidModelStateResponse
{
    private const string JsonPathPrefix = "$";

    public static IActionResult Create(ActionContext context)
    {
        var entries = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToList();

        // Si el body falta o no se pudo leer, MVC además marca su parámetro como faltante: ese error no aporta.
        var hasJsonErrors = entries.Any(entry =>
            entry.Key.Length == 0 || entry.Key.StartsWith(JsonPathPrefix, StringComparison.Ordinal));
        var bodyParameters = context.ActionDescriptor.Parameters
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Body)
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);

        var errors = entries
            .Where(entry => !(hasJsonErrors && bodyParameters.Contains(entry.Key)))
            .SelectMany(entry => entry.Value!.Errors.Select(error => (entry.Key, MessageFor(entry.Key, error))));
        var problem = ProblemFactory.Validation(errors);
        ProblemFactory.Customize(new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem });

        return new BadRequestObjectResult(problem) { ContentTypes = { ProblemFactory.ProblemJsonContentType } };
    }

    // Los mensajes del deserializador nombran tipos .NET internos: no se devuelven al cliente.
    private static string MessageFor(string key, ModelError error) =>
        key.StartsWith(JsonPathPrefix, StringComparison.Ordinal) || string.IsNullOrEmpty(error.ErrorMessage)
            ? "El valor es inválido o la propiedad no existe en el contrato."
            : error.ErrorMessage;
}
