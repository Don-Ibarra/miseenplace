using MiseEnPlace.Domain.Common;

namespace MiseEnPlace.Domain.Scheduling.Exceptions;

public sealed class EmptyRecipeGraphException()
    : DomainException("empty-recipe-graph", "La receta no tiene pasos: no hay nada que planificar.");
