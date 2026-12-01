namespace MiseEnPlace.Presentation.Contracts;

public sealed record CreateKitchenSessionRequest(Guid RecipeId, DateTimeOffset TargetServeTimeUtc);
