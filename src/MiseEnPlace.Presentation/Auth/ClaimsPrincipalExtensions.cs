using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace MiseEnPlace.Presentation.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// El <c>ChefId</c> sale del claim <c>sub</c>: el JwtBearer no remapea claims (<c>MapInboundClaims = false</c>).
    /// </summary>
    public static bool TryGetChefId([NotNullWhen(true)] this ClaimsPrincipal? user, out Guid chefId)
    {
        chefId = Guid.Empty;
        return user?.Identity?.IsAuthenticated == true
            && Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out chefId)
            && chefId != Guid.Empty;
    }

    public static Guid GetChefId(this ClaimsPrincipal? user) =>
        user.TryGetChefId(out var chefId)
            ? chefId
            : throw new UnauthorizedAccessException("El request no tiene un chef autenticado.");
}
