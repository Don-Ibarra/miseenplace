namespace MiseEnPlace.Application.Common.Exceptions;

public sealed class RecipeHasActiveSessionsException(Guid recipeId, IReadOnlyList<Guid> activeSessionIds)
    : Exception("La receta tiene sesiones de pase planificadas o en curso: cancelalas antes de borrarla.")
{
    public const string Code = "recipe-has-active-sessions";

    public Guid RecipeId { get; } = recipeId;

    public IReadOnlyList<Guid> ActiveSessionIds { get; } = activeSessionIds;
}
