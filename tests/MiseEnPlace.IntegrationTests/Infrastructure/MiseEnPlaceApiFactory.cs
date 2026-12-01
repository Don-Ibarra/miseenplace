using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MiseEnPlace.Infrastructure.Identity;

namespace MiseEnPlace.IntegrationTests.Infrastructure;

/// <summary>API real contra el PostgreSQL del contenedor (SPEC §8.3).</summary>
public class MiseEnPlaceApiFactory(PostgresFixture postgres) : WebApplicationFactory<Program>
{
    public const string HubPath = "/hubs/kitchen-pass";

    private readonly string _connectionString = postgres.CreateDatabaseConnectionString();

    /// <summary>
    /// Se aplican con <c>UseSetting</c> y no con <c>ConfigureAppConfiguration</c>: Infrastructure lee
    /// <c>KitchenPass:TickerEnabled</c> al registrar servicios, antes de que se sumen las fuentes tardías.
    /// </summary>
    protected virtual IReadOnlyDictionary<string, string?> Settings => new Dictionary<string, string?>
    {
        ["ConnectionStrings:MiseEnPlace"] = _connectionString,
        ["Database:ApplyMigrationsOnStartup"] = "true",
        ["Seed:DemoData"] = "false",
        ["KitchenPass:TickerEnabled"] = "false",
        ["Auth:DemoTokenEndpointEnabled"] = "true",
        ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Security:HttpsRedirection"] = "false",
        ["OpenApi:Enabled"] = "false",
        // Todos los tests piden tokens desde la misma "IP": el límite real (10/min) cortaría la suite.
        ["RateLimiting:DemoToken:PermitLimit"] = "100000",
        ["RateLimiting:Api:PermitLimit"] = "100000",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }

    public Task<AuthenticatedClient> CreateChefAsync(string? chefHandle = null) =>
        AuthenticatedClient.CreateAsync(CreateClient(), chefHandle ?? AuthenticatedClient.NewHandle());

    /// <summary>Token firmado por la misma clave que valida la API, sin pasar por el endpoint demo.</summary>
    public string IssueToken(string chefHandle) =>
        Services.GetRequiredService<DemoTokenIssuer>().Issue(chefHandle).AccessToken;

    /// <summary>Conexión al hub sobre el TestServer: long polling, porque el TestServer no expone sockets reales.</summary>
    public HubConnection CreateHubConnection(string? accessToken)
    {
        var server = Server;
        return new HubConnectionBuilder()
            .WithUrl(new Uri(server.BaseAddress, HubPath), options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                if (accessToken is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
                }
            })
            .AddJsonProtocol(options => ApiJson.Configure(options.PayloadSerializerOptions))
            .Build();
    }
}

/// <summary>Variante para <c>RateLimit_ExceedsPermit_Returns429WithRetryAfter</c>.</summary>
public sealed class RateLimitingApiFactory(PostgresFixture postgres) : MiseEnPlaceApiFactory(postgres)
{
    public const int ApiPermitLimit = 5;

    protected override IReadOnlyDictionary<string, string?> Settings =>
        new Dictionary<string, string?>(base.Settings)
        {
            ["RateLimiting:Api:PermitLimit"] = ApiPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
}
