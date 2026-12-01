using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MiseEnPlace.Infrastructure.Identity;

/// <summary>Clave HS256 compartida por el emisor de tokens demo y la validación del JwtBearer.</summary>
public sealed partial class SigningKeyProvider
{
    public SigningKeyProvider(IOptions<JwtOptions> options, IHostEnvironment environment,
        ILogger<SigningKeyProvider> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var configured = options.Value.SigningKey;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            Key = new SymmetricSecurityKey(Decode(configured));
            return;
        }

        if (environment.IsProduction())
        {
            throw new InvalidOperationException(
                "Falta Jwt:SigningKey. En Production la clave se pasa por la variable de entorno Jwt__SigningKey.");
        }

        LogEphemeralKey(logger);
        Key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(JwtOptions.MinimumSigningKeyBytes));
    }

    public SymmetricSecurityKey Key { get; }

    public static bool IsValidKey(string? base64) =>
        string.IsNullOrWhiteSpace(base64) || TryDecode(base64, out _);

    private static byte[] Decode(string base64) =>
        TryDecode(base64, out var bytes)
            ? bytes
            : throw new InvalidOperationException(
                $"Jwt:SigningKey tiene que ser Base64 de al menos {JwtOptions.MinimumSigningKeyBytes} bytes.");

    private static bool TryDecode(string base64, out byte[] bytes)
    {
        var buffer = new byte[base64.Length];
        if (Convert.TryFromBase64String(base64, buffer, out var written)
            && written >= JwtOptions.MinimumSigningKeyBytes)
        {
            bytes = buffer[..written];
            return true;
        }

        bytes = [];
        return false;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Jwt:SigningKey no está configurada: se usa una clave efímera y los tokens se invalidan al reiniciar")]
    private static partial void LogEphemeralKey(ILogger logger);
}
