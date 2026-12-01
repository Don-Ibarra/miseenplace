using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using MiseEnPlace.Presentation.Auth;
using MiseEnPlace.Presentation.ErrorHandling;

namespace MiseEnPlace.Presentation.Security;

public sealed class FixedWindowSettings
{
    public int PermitLimit { get; set; }

    public int WindowSeconds { get; set; } = 60;
}

/// <summary>Sección <c>RateLimiting</c>.</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public FixedWindowSettings Api { get; set; } = new() { PermitLimit = 120 };

    public FixedWindowSettings DemoToken { get; set; } = new() { PermitLimit = 10 };
}

/// <summary>Políticas de SPEC §7.6.</summary>
public static class RateLimitingSetup
{
    public const string ApiPolicy = "api";
    public const string DemoTokenPolicy = "demo-token";

    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.SectionName));

        // Los límites se leen por request (IOptions) y no al registrar: los tests de integración los sobreescriben.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ApiPolicy, httpContext =>
            {
                var key = httpContext.User.TryGetChefId(out var chefId)
                    ? $"sub:{chefId:N}"
                    : $"ip:{RemoteIp(httpContext)}";
                return FixedWindow(key, Settings(httpContext).Api);
            });
            options.AddPolicy(DemoTokenPolicy, httpContext =>
                FixedWindow($"ip:{RemoteIp(httpContext)}", Settings(httpContext).DemoToken));
            options.OnRejected = WriteRejectionAsync;
        });

        return services;
    }

    /// <summary>
    /// Aplica <see cref="ApiPolicy"/> salvo que el endpoint ya declare su política: el
    /// <c>RequireRateLimiting</c> estándar se agrega después de los atributos y pisaría <c>[EnableRateLimiting]</c>.
    /// </summary>
    public static TBuilder RequireApiRateLimiting<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint =>
        {
            if (!endpoint.Metadata.OfType<EnableRateLimitingAttribute>().Any())
            {
                endpoint.Metadata.Add(new EnableRateLimitingAttribute(ApiPolicy));
            }
        });
        return builder;
    }

    private static RateLimitingOptions Settings(HttpContext httpContext) =>
        httpContext.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;

    private static string RemoteIp(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";

    private static RateLimitPartition<string> FixedWindow(string key, FixedWindowSettings settings) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = settings.PermitLimit,
            Window = TimeSpan.FromSeconds(settings.WindowSeconds),
            QueueLimit = 0,
            AutoReplenishment = true,
        });

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            httpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = ProblemFactory.Create(StatusCodes.Status429TooManyRequests,
                    ProblemTypes.RateLimitExceeded, "Se superó el límite de solicitudes. Reintentá más tarde."),
            });
    }
}
