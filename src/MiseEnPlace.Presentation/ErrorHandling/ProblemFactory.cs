using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MiseEnPlace.Presentation.ErrorHandling;

public static class ProblemFactory
{
    public const string ProblemJsonContentType = "application/problem+json";

    public static ProblemDetails Create(int status, string code, string? detail,
        IReadOnlyDictionary<string, object?>? extensions = null)
    {
        var problem = new ProblemDetails
        {
            Type = ProblemTypes.TypeFor(code),
            Title = ProblemTypes.TitleFor(code),
            Status = status,
            Detail = detail,
        };
        if (extensions is not null)
        {
            foreach (var (key, value) in extensions)
            {
                problem.Extensions[key] = value;
            }
        }

        return problem;
    }

    public static ValidationProblemDetails Validation(IEnumerable<(string Key, string Message)> errors)
    {
        var grouped = errors
            .GroupBy(e => ToCamelCasePath(e.Key), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Message).Distinct(StringComparer.Ordinal).ToArray(),
                StringComparer.Ordinal);

        return new ValidationProblemDetails(grouped)
        {
            Type = ProblemTypes.TypeFor(ProblemTypes.ValidationFailed),
            Title = ProblemTypes.TitleFor(ProblemTypes.ValidationFailed),
            Status = StatusCodes.Status400BadRequest,
        };
    }

    /// <summary>
    /// Completa lo que lleva todo ProblemDetails: <c>type</c> propio también en los que escribe el framework
    /// (status code pages), <c>instance</c> y <c>traceId</c>.
    /// </summary>
    public static void Customize(ProblemDetailsContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var problem = context.ProblemDetails;
        var isOwnType = problem.Type?.StartsWith(ProblemTypes.UrnPrefix, StringComparison.Ordinal) == true;
        if (!isOwnType && problem.Status is { } status && ProblemTypes.CodesByStatus.TryGetValue(status, out var code))
        {
            problem.Type = ProblemTypes.TypeFor(code);
            problem.Title = ProblemTypes.TitleFor(code);
        }

        problem.Instance ??= context.HttpContext.Request.Path;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    }

    /// <summary><c>Elements[3].XMm</c> → <c>elements[3].xMm</c>: camelCase por segmento, como el JSON.</summary>
    public static string ToCamelCasePath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }
}
