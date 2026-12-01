using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MiseEnPlace.Infrastructure.Identity;
using MiseEnPlace.Presentation.ErrorHandling;

namespace MiseEnPlace.Presentation.Auth;

internal static class JwtAuthenticationSetup
{
    public const string KitchenPassHubPath = "/hubs/kitchen-pass";

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Emisor, audiencia y clave salen de Infrastructure: el mismo SigningKeyProvider firma los tokens demo.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, SigningKeyProvider>((options, jwtOptions, signingKeys) =>
            {
                var jwt = jwtOptions.Value;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKeys.Key,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtRegisteredClaimNames.Name,
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ReadHubAccessToken,
                    OnChallenge = WriteUnauthorizedProblemAsync,
                };
            });

        return services;
    }

    // El handshake WebSocket no admite el header Authorization: solo para el hub se acepta el token en la query.
    private static Task ReadHubAccessToken(MessageReceivedContext context)
    {
        var accessToken = context.Request.Query["access_token"].ToString();
        if (!string.IsNullOrEmpty(accessToken) && context.Request.Path.StartsWithSegments(KitchenPassHubPath))
        {
            context.Token = accessToken;
        }

        return Task.CompletedTask;
    }

    private static async Task WriteUnauthorizedProblemAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        var httpContext = context.HttpContext;
        httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
        httpContext.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
        await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = ProblemFactory.Create(StatusCodes.Status401Unauthorized, ProblemTypes.Unauthorized,
                    "Falta el token de acceso o no es válido."),
            });
    }
}
