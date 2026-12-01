namespace MiseEnPlace.Application.Common.Exceptions;

/// <summary>El recurso no existe o pertenece a otro chef: ambos casos responden igual para no revelar existencia.</summary>
public sealed class NotFoundException(string resourceName)
    : Exception($"El recurso '{resourceName}' no existe.")
{
    public const string Code = "resource-not-found";

    public string ResourceName { get; } = resourceName;
}
