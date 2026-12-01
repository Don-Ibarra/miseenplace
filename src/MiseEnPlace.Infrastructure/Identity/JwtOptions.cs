namespace MiseEnPlace.Infrastructure.Identity;

/// <summary>Sección <c>Jwt</c> de la configuración.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public const int MinimumSigningKeyBytes = 32;

    public string Issuer { get; set; } = "miseenplace-api";

    public string Audience { get; set; } = "miseenplace-clients";

    /// <summary>Base64 de al menos 32 bytes. Solo por variable de entorno o user-secrets, nunca en appsettings.</summary>
    public string? SigningKey { get; set; }

    public int AccessTokenLifetimeMinutes { get; set; } = 480;
}
