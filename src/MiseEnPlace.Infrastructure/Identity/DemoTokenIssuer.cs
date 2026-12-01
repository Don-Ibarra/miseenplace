using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MiseEnPlace.Infrastructure.Identity;

/// <summary>Emite tokens para la demo: no hay contraseñas, el handle identifica al chef.</summary>
public sealed class DemoTokenIssuer(
    IOptions<JwtOptions> options,
    SigningKeyProvider signingKeyProvider,
    TimeProvider timeProvider)
{
    private readonly JsonWebTokenHandler _handler = new();

    public (string AccessToken, DateTimeOffset ExpiresAtUtc, Guid ChefId) Issue(string chefHandle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chefHandle);

        var jwt = options.Value;
        var chefId = DeterministicGuid.ForChefHandle(chefHandle);
        var now = timeProvider.GetUtcNow();
        var expiresAtUtc = now.AddMinutes(jwt.AccessTokenLifetimeMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAtUtc.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, chefId.ToString()),
                new Claim(JwtRegisteredClaimNames.Name, chefHandle),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            SigningCredentials = new SigningCredentials(signingKeyProvider.Key, SecurityAlgorithms.HmacSha256),
        };

        return (_handler.CreateToken(descriptor), expiresAtUtc, chefId);
    }
}
