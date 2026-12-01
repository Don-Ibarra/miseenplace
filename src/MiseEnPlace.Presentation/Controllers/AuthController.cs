using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MiseEnPlace.Infrastructure.Identity;
using MiseEnPlace.Presentation.Contracts;
using MiseEnPlace.Presentation.OpenApi;
using MiseEnPlace.Presentation.Security;

namespace MiseEnPlace.Presentation.Controllers;

/// <summary>Solo existe con <c>Auth:DemoTokenEndpointEnabled = true</c>.</summary>
[ApiController]
[Route("api/v1/auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSetup.DemoTokenPolicy)]
[ProducesProblem(StatusCodes.Status429TooManyRequests)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public sealed partial class AuthController(DemoTokenIssuer tokenIssuer) : ControllerBase
{
    /// <summary>Emite un token demo para el chef identificado por su handle.</summary>
    [HttpPost("demo-token")]
    [ProducesResponseType<DemoTokenResponse>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    public ActionResult<DemoTokenResponse> IssueToken(DemoTokenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ChefHandle is null || !ChefHandleRegex().IsMatch(request.ChefHandle))
        {
            throw new ValidationException(
            [
                new ValidationFailure(nameof(DemoTokenRequest.ChefHandle),
                    "El handle tiene que tener entre 3 y 32 caracteres: minúsculas, dígitos o guiones."),
            ]);
        }

        var (accessToken, expiresAtUtc, chefId) = tokenIssuer.Issue(request.ChefHandle);
        return Ok(new DemoTokenResponse(accessToken, "Bearer", expiresAtUtc, chefId));
    }

    [GeneratedRegex("^[a-z0-9-]{3,32}$", RegexOptions.CultureInvariant)]
    private static partial Regex ChefHandleRegex();
}
