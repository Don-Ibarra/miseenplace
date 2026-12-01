namespace MiseEnPlace.Presentation.Contracts;

/// <param name="ChefHandle">Identificador del chef demo: <c>^[a-z0-9-]{3,32}$</c>.</param>
public sealed record DemoTokenRequest(string ChefHandle);

public sealed record DemoTokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAtUtc, Guid ChefId);
