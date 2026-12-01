using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace MiseEnPlace.IntegrationTests.Infrastructure;

/// <summary>Verifica el contrato RFC 9457 de SPEC §7.4 y devuelve el cuerpo para mirar las extensiones.</summary>
public static class ProblemAssertions
{
    public const string ProblemJson = "application/problem+json";
    public const string TypePrefix = "urn:miseenplace:problem:";

    public static async Task<JsonElement> ShouldBeProblemAsync(this HttpResponseMessage response,
        HttpStatusCode status, string code)
    {
        ArgumentNullException.ThrowIfNull(response);

        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(status, body);
        response.Content.Headers.ContentType?.MediaType.Should().Be(ProblemJson, body);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement.Clone();
        root.GetProperty("type").GetString().Should().Be(TypePrefix + code, body);
        root.GetProperty("status").GetInt32().Should().Be((int)status, body);
        root.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        root.TryGetProperty("traceId", out _).Should().BeTrue("todo ProblemDetails lleva traceId");
        return root;
    }

    /// <summary>Claves de <c>errors</c> de un 400 de validación (camelCase, como el JSON).</summary>
    public static IReadOnlyList<string> ErrorKeys(this JsonElement problem) =>
        [.. problem.GetProperty("errors").EnumerateObject().Select(p => p.Name)];
}
