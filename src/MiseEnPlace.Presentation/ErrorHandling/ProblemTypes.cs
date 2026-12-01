using System.Collections.Frozen;

namespace MiseEnPlace.Presentation.ErrorHandling;

/// <summary>Códigos de <c>type</c> (<c>urn:miseenplace:problem:{code}</c>) y su <c>title</c> fijo (SPEC §7.4).</summary>
public static class ProblemTypes
{
    public const string UrnPrefix = "urn:miseenplace:problem:";

    public const string ResourceNotFound = "resource-not-found";
    public const string RecipeHasActiveSessions = "recipe-has-active-sessions";
    public const string ConcurrencyConflict = "concurrency-conflict";
    public const string ValidationFailed = "validation-failed";
    public const string Unauthorized = "unauthorized";
    public const string RateLimitExceeded = "rate-limit-exceeded";
    public const string PayloadTooLarge = "payload-too-large";
    public const string InternalError = "internal-error";

    public static FrozenDictionary<string, string> Titles { get; } = new Dictionary<string, string>
    {
        ["domain-validation"] = "Un valor viola las reglas del dominio.",
        ["duplicate-step-code"] = "Ya existe un paso con ese código en la receta.",
        ["unknown-step-reference"] = "El paso referenciado no pertenece a la receta.",
        ["self-dependency"] = "Un paso no puede depender de sí mismo.",
        ["duplicate-dependency"] = "La dependencia ya existe.",
        ["dependency-cycle"] = "La dependencia generaría un ciclo en el grafo de la receta.",
        ["recipe-limit-exceeded"] = "Se superó un límite de tamaño de la receta.",
        ["step-referenced-by-plating"] = "El paso está referenciado por elementos del emplatado.",
        ["element-outside-plate"] = "Un elemento del emplatado queda fuera del plato.",
        ["empty-recipe-graph"] = "La receta no tiene pasos para planificar.",
        ["thermal-window-violation"] = "El plan supera la ventana térmica de al menos un componente.",
        ["target-serve-time-too-soon"] = "No hay tiempo suficiente para llegar al horario de despacho.",
        ["invalid-session-state"] = "La sesión no admite esa acción en su estado actual.",
        ["invalid-step-state"] = "El paso no admite esa acción en su estado actual.",
        ["step-not-ready"] = "El paso tiene predecesores sin terminar.",
        [ResourceNotFound] = "El recurso no existe.",
        [RecipeHasActiveSessions] = "La receta tiene sesiones de pase activas.",
        [ConcurrencyConflict] = "El recurso fue modificado por otra operación.",
        [ValidationFailed] = "El request tiene errores de validación.",
        [Unauthorized] = "Se requiere autenticación.",
        [RateLimitExceeded] = "Demasiadas solicitudes.",
        [PayloadTooLarge] = "El cuerpo del request supera el tamaño permitido.",
        [InternalError] = "Error interno del servidor.",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Código que se asigna por status cuando el framework escribe un ProblemDetails sin <c>type</c> propio.</summary>
    public static FrozenDictionary<int, string> CodesByStatus { get; } = new Dictionary<int, string>
    {
        [StatusCodes.Status400BadRequest] = ValidationFailed,
        [StatusCodes.Status401Unauthorized] = Unauthorized,
        [StatusCodes.Status404NotFound] = ResourceNotFound,
        [StatusCodes.Status413PayloadTooLarge] = PayloadTooLarge,
        [StatusCodes.Status429TooManyRequests] = RateLimitExceeded,
        [StatusCodes.Status500InternalServerError] = InternalError,
    }.ToFrozenDictionary();

    public static string TypeFor(string code) => UrnPrefix + code;

    public static string TitleFor(string code) =>
        Titles.TryGetValue(code, out var title) ? title : Titles[InternalError];
}
